using Microsoft.AspNetCore.Hosting;
using SmartNutriTracker.Web.Modules.Alimentos;
using SmartNutriTracker.Web.Modules.Alimentos.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Middlewares;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

// ASP.NET Core ejecuta automáticamente los IHostingStartup del ensamblado de la aplicación.
// Así el Equipo 3 registra sus servicios en el contenedor IoC SIN modificar Program.cs (regla de oro del README).
[assembly: HostingStartup(typeof(AlimentosModulo))]

namespace SmartNutriTracker.Web.Modules.Alimentos;

/// <summary>
/// Punto de registro del Módulo 03 (equivale a las líneas builder.Services.AddScoped(...) de las prácticas 23–25).
/// </summary>
public class AlimentosModulo : IHostingStartup
{
    /// <summary>La API acepta la cookie de las vistas Razor y el token JWT de Swagger.</summary>
    public const string EsquemasAuth = "Cookies,Bearer";

    /// <summary>
    /// Roles que pueden crear, editar o eliminar alimentos, evaluaciones y menús.
    /// El Médico tiene las mismas funciones que el Nutricionista.
    /// </summary>
    public const string RolesEscritura = "Nutricionista,Médico,Admin";

    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Patrón Repositorio + Unit of Work (Prácticas 23 y 25)
            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped<IAlimentoRepository, AlimentoRepository>();
            services.AddScoped<IMenuRepository, MenuRepository>();
            services.AddScoped<IEvaluacionRepository, EvaluacionRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();

            // Servicios de negocio del módulo
            services.AddScoped<IAlimentoService, AlimentoService>();
            services.AddScoped<IMenuService, MenuService>();
            services.AddScoped<IEvaluacionService, EvaluacionService>();
            services.AddScoped<INutricionEstudianteService, NutricionEstudianteService>();
            services.AddScoped<ISeguimientoService, SeguimientoService>();

            // Crea las tablas del módulo si la BD ya existía y carga el catálogo inicial
            services.AddHostedService<AlimentosDbSetup>();

            // Middleware de excepciones solo para las rutas de este módulo
            services.AddTransient<IStartupFilter, AlimentosStartupFilter>();
        });
    }
}

/// <summary>Inserta AlimentosExceptionMiddleware al inicio del pipeline únicamente para /api/alimentos y /api/menus.</summary>
public class AlimentosStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseWhen(
            ctx => ctx.Request.Path.StartsWithSegments("/api/alimentos") || ctx.Request.Path.StartsWithSegments("/api/menus")
                || ctx.Request.Path.StartsWithSegments("/api/evaluaciones") || ctx.Request.Path.StartsWithSegments("/api/nutricion")
                || ctx.Request.Path.StartsWithSegments("/api/habitos") || ctx.Request.Path.StartsWithSegments("/api/recomendaciones")
                || ctx.Request.Path.StartsWithSegments("/api/notificaciones"),
            rama => rama.UseMiddleware<AlimentosExceptionMiddleware>());
        next(app);
    };
}
