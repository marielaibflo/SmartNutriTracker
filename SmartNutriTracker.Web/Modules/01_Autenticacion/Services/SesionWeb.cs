using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SmartNutriTracker.Web.Core.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

/// <summary>Crea la cookie de sesión con los claims del usuario (usado por login normal, Google, activación y cambio de clave).</summary>
public static class SesionWeb
{
    public const string ClaimDebeCambiar = "DebeCambiarPassword";
    public const string ClaimMetodo = "MetodoAcceso";

    public static async Task IniciarAsync(HttpContext http, Usuario usuario, string jwt, bool recordarme, bool debeCambiar, string metodo)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.NombreCompleto),
            new(ClaimTypes.Email, usuario.Email),
            new(ClaimTypes.Role, usuario.Rol),
            new("EquipoAsignado", usuario.EquipoAsignado),
            new("JwtToken", jwt),
            new(ClaimMetodo, metodo)
        };
        if (debeCambiar) claims.Add(new Claim(ClaimDebeCambiar, "1"));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = recordarme && !debeCambiar,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(recordarme ? 8 : 2),
                AllowRefresh = true
            });
    }

    /// <summary>Destino inicial según el rol (cada rol ve su propio panel).</summary>
    public static string Inicio(string rol) => rol switch
    {
        "Estudiante" => "/Modules/03_Alimentos/MiNutricion",
        _ => "/Dashboard"
    };

    /// <summary>Solo se aceptan direcciones locales para evitar redirecciones abiertas.</summary>
    public static string DestinoSeguro(string? returnUrl, string rol) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
            ? returnUrl
            : Inicio(rol);
}
