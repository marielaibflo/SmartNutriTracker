using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

var builder = WebApplication.CreateBuilder(args);

// ============================================================================
// 1. BASE DE DATOS
//    "BaseDeDatos:Proveedor" en appsettings.json decide dónde se guardan los datos:
//      - "PostgreSql" → Supabase (PostgreSQL en la nube): todo el grupo comparte la misma base.
//                       Usa ConnectionStrings:PostgreSqlConnection.
//      - "Sqlite"     → archivo local SmartNutriTracker.db (cada compañero tiene sus propios datos).
//      - "SqlServer"  → SQL Server / Azure SQL con ConnectionStrings:SqlServerConnection.
// ============================================================================
// PostgreSQL: el proyecto guarda fechas con DateTime.Now (hora local). Este modo las guarda tal cual
// (timestamp without time zone), igual que en SQLite, en lugar de exigir fechas UTC.
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var proveedorBd = builder.Configuration["BaseDeDatos:Proveedor"] ?? "Sqlite";
var cadenaNube = builder.Configuration.GetConnectionString("PostgreSqlConnection");
var rutaCopiaLocal = EstadoBaseDatos.RutaCopia(builder.Configuration, builder.Environment);

if (proveedorBd.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
{
    // Nube + copia local: si la nube no responde al arrancar, se trabaja con la copia local.
    if (EstadoBaseDatos.NubeDisponible(cadenaNube))
    {
        EstadoBaseDatos.Modo = "Nube";
    }
    else
    {
        EstadoBaseDatos.Modo = "SinConexion";
        if (File.Exists(rutaCopiaLocal)) EstadoBaseDatos.UltimaCopia = File.GetLastWriteTime(rutaCopiaLocal);
        Console.WriteLine($"[BASE DE DATOS] Sin conexión con la nube: se usa la copia local {rutaCopiaLocal}");
    }
}

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (EstadoBaseDatos.Modo == "Nube")
    {
        // Nota: sin EnableRetryOnFailure porque el Módulo 02 usa transacciones manuales.
        options.UseNpgsql(cadenaNube);
    }
    else if (EstadoBaseDatos.SinConexion)
    {
        options.UseSqlite($"Data Source={rutaCopiaLocal}");
    }
    else if (proveedorBd.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        EstadoBaseDatos.Modo = "SqlServer";
        options.UseSqlServer(builder.Configuration.GetConnectionString("SqlServerConnection"));
    }
    else
    {
        var sqliteConnection = builder.Configuration.GetConnectionString("SqliteConnection")
                               ?? "Data Source=SmartNutriTracker.db";
        options.UseSqlite(sqliteConnection);
    }
});
builder.Services.AddHostedService<CopiaLocalService>();

// ============================================================================
// 2. SEGURIDAD DUAL: COOKIES (Vistas Razor) + JWT BEARER (API REST /api/...)
// ============================================================================
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

var jwtSettings = builder.Configuration.GetSection("JwtSettings");
// La clave JWT ya no está en el repositorio: ver Core/Security/ClaveJwt.cs (user-secrets o variable de entorno).
var claveJwt = ClaveJwt.Obtener(builder.Configuration);
var issuer = jwtSettings["Issuer"] ?? "SmartNutriTracker.Innovare";
var audience = jwtSettings["Audience"] ?? "SmartNutriTracker.Equipos";

var autenticacion = builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "SmartNutriTracker.Innovare.Auth";
        options.Cookie.HttpOnly = true;                               // JavaScript no puede leerla
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // solo HTTPS cuando el sitio usa HTTPS
        options.Cookie.SameSite = SameSiteMode.Lax;                   // protege contra CSRF y permite volver desde Google
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);            // se cierra tras 30 min sin actividad
        options.SlidingExpiration = true;
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccesoDenegado";
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.RequireHttpsMetadata = false;
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(claveJwt),
            ClockSkew = TimeSpan.Zero
        };
    });

// Equipo 1: bloqueo por intentos, límite de peticiones, Google, activación de cuentas y cambio obligatorio de clave.
builder.AgregarSeguridadEquipo1(autenticacion);

builder.Services.AddAuthorization();

// ============================================================================
// 3. RAZOR PAGES (Soporta /Pages y /Modules/0X_...) + API CONTROLLERS + CORS
// ============================================================================
builder.Services.AddRazorPages(options =>
{
    options.RootDirectory = "/";
    options.Conventions.AddPageRoute("/Pages/Account/Login", "");
});

builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// ============================================================================
// 4. SWAGGER UI (/swagger) CON DEFINICIÓN DE SEGURIDAD BEARER JWT
// ============================================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SmartNutriTracker API - Colegio Innovare",
        Version = "v1.0",
        Description = "API REST Modular (6 Equipos de Desarrollo) con Autenticación JWT Bearer y Roles."
    });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Ingresa el token JWT en formato: Bearer {tu_token}",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
        }
    };

    c.AddSecurityDefinition("Bearer", securityScheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { securityScheme, Array.Empty<string>() }
    });
});

var app = builder.Build();

// Publicación en la nube (Render, Azure, etc.): el proxy recibe HTTPS y reenvía la petición.
// Con esto la app conoce la IP real del usuario (límite de intentos) y que la conexión es HTTPS (cookies seguras).
var opcionesProxy = new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
opcionesProxy.KnownNetworks.Clear();
opcionesProxy.KnownProxies.Clear();
app.UseForwardedHeaders(opcionesProxy);

// ============================================================================
// 5. SIEMBRA AUTOMÁTICA DE LAS 6 CREDENCIALES POR EQUIPO AL ARRANCAR
// ============================================================================
// Base nueva en la nube (Supabase): crea las tablas si todavía no existen.
await EsquemaIncremental.PrepararBaseNuevaAsync(app.Services);
await DbInitializer.InitializeAsync(app.Services);

// Equipo 2: cuentas Docente / Estudiante / Nutricionista + estudiantes de prueba (HU-08 a HU-12)
await PerfilReportesSeed.InitializeAsync(app.Services);

// ============================================================================
// 6. PIPELINE HTTP MIDDLEWARE
// ============================================================================
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "SmartNutriTracker API v1 - Colegio Innovare");
    c.RoutePrefix = "swagger";
    c.DocumentTitle = "Swagger UI - SmartNutriTracker API";
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UsarSeguridadEquipo1();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("AllowAll");

app.UseAuthentication();
app.UsarCambioObligatorioDePassword();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

app.Run();
