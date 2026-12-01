using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using SmartNutriTracker.Web.Modules.Autenticacion.Data;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Autenticacion;

/// <summary>
/// Equipo 1 – Seguridad del inicio de sesión. Se registra desde Program.cs con
/// builder.AgregarSeguridadEquipo1() y app.UsarSeguridadEquipo1().
/// </summary>
public static class SeguridadModulo
{
    public const string EsquemaExterno = "Externo";
    public const string EsquemaGoogle = "Google";
    public const string PoliticaLogin = "login";

    /// <summary>Google solo se activa si ClientId y ClientSecret están configurados.</summary>
    public static bool GoogleConfigurado(IConfiguration c) =>
        !string.IsNullOrWhiteSpace(c["Autenticacion:Google:ClientId"]) && !string.IsNullOrWhiteSpace(c["Autenticacion:Google:ClientSecret"]);

    public static WebApplicationBuilder AgregarSeguridadEquipo1(this WebApplicationBuilder builder, AuthenticationBuilder auth)
    {
        var services = builder.Services;
        services.AddScoped<ILoginSeguroService, LoginSeguroService>();
        services.AddScoped<IActivacionCuentaService, ActivacionCuentaService>();
        services.AddScoped<IFotoPerfilService, FotoPerfilService>();
        services.AddScoped<RespaldoService>();
        services.AddHostedService<SeguridadDbSetup>();

        // ---- Límite de peticiones: frena ataques automáticos al login, la activación y la API de login ----
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync("Demasiados intentos desde esta conexión. Espera un minuto y vuelve a intentar.", ct);
            };
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                var ruta = http.Request.Path.Value?.ToLowerInvariant() ?? "";
                var esSensible = HttpMethods.IsPost(http.Request.Method) &&
                                 (ruta.StartsWith("/account/login") || ruta.StartsWith("/account/activar") ||
                                  ruta.StartsWith("/account/cambiarpassword") || ruta == "/api/auth/login");
                if (!esSensible) return RateLimitPartition.GetNoLimiter("libre");

                var ip = http.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
                return RateLimitPartition.GetFixedWindowLimiter("login:" + ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,            // un aula entera puede compartir la misma IP
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
            });
        });

        // ---- Inicio de sesión con Google (OAuth 2.0 + PKCE, sin paquetes extra) ----
        auth.AddCookie(EsquemaExterno, o =>
        {
            o.Cookie.Name = "SmartNutriTracker.Externo";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
        });

        if (GoogleConfigurado(builder.Configuration))
        {
            auth.AddOAuth(EsquemaGoogle, "Google", o =>
            {
                o.ClientId = builder.Configuration["Autenticacion:Google:ClientId"]!;
                o.ClientSecret = builder.Configuration["Autenticacion:Google:ClientSecret"]!;
                o.AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
                o.TokenEndpoint = "https://oauth2.googleapis.com/token";
                o.UserInformationEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
                o.CallbackPath = "/signin-google";
                o.SignInScheme = EsquemaExterno;
                o.UsePkce = true;
                o.Scope.Add("openid");
                o.Scope.Add("email");
                o.Scope.Add("profile");
                o.AuthorizationEndpoint += "?prompt=select_account";

                o.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "sub");
                o.ClaimActions.MapJsonKey(ClaimTypes.Email, "email");
                o.ClaimActions.MapJsonKey(ClaimTypes.Name, "name");
                o.ClaimActions.MapJsonKey("email_verified", "email_verified");
                o.ClaimActions.MapJsonKey("picture", "picture");

                o.Events = new OAuthEvents
                {
                    OnCreatingTicket = async ctx =>
                    {
                        using var req = new HttpRequestMessage(HttpMethod.Get, ctx.Options.UserInformationEndpoint);
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ctx.AccessToken);
                        using var resp = await ctx.Backchannel.SendAsync(req, ctx.HttpContext.RequestAborted);
                        resp.EnsureSuccessStatusCode();
                        using var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                        ctx.RunClaimActions(json.RootElement);
                    },
                    OnRemoteFailure = ctx =>
                    {
                        ctx.Response.Redirect("/Account/Login?error=google");
                        ctx.HandleResponse();
                        return Task.CompletedTask;
                    }
                };
            });
        }

        return builder;
    }

    public static WebApplication UsarSeguridadEquipo1(this WebApplication app)
    {
        // Cabeceras de seguridad básicas para todas las respuestas.
        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            await next();
        });

        app.UseRateLimiter();

        if (ClaveJwtAleatoria(app))
            app.Logger.LogWarning("[SEGURIDAD] JwtSettings:SecretKey no está configurada: se usa una clave aleatoria (los tokens JWT vencen al reiniciar). " +
                                  "Configúrala con: dotnet user-secrets set \"JwtSettings:SecretKey\" \"<clave de 32+ caracteres>\"");
        return app;
    }

    /// <summary>Después de UseAuthentication: obliga a cambiar la contraseña temporal antes de usar el sistema.</summary>
    public static WebApplication UsarCambioObligatorioDePassword(this WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            if (ctx.User.Identity?.IsAuthenticated == true && ctx.User.HasClaim(SesionWeb.ClaimDebeCambiar, "1"))
            {
                var ruta = ctx.Request.Path.Value?.ToLowerInvariant() ?? "";
                var permitida = ruta.StartsWith("/account/cambiarpassword") || ruta.StartsWith("/account/logout") ||
                                ruta.StartsWith("/css") || ruta.StartsWith("/js") || ruta.StartsWith("/lib") ||
                                ruta.StartsWith("/images") || ruta.StartsWith("/favicon");
                if (!permitida)
                {
                    if (ruta.StartsWith("/api"))
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await ctx.Response.WriteAsJsonAsync(new { mensaje = "Debes cambiar tu contraseña temporal antes de continuar." });
                        return;
                    }
                    ctx.Response.Redirect("/Account/CambiarPassword");
                    return;
                }
            }
            await next();
        });
        return app;
    }

    private static bool ClaveJwtAleatoria(WebApplication app)
    {
        Core.Security.ClaveJwt.Obtener(app.Configuration);
        return Core.Security.ClaveJwt.EsAleatoria;
    }
}
