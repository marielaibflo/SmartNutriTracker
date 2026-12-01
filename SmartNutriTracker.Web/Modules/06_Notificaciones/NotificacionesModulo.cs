using Microsoft.OpenApi.Models;
using SmartNutriTracker.Web.Modules.Notificaciones;
using SmartNutriTracker.Web.Modules.Notificaciones.Data;
using SmartNutriTracker.Web.Modules.Notificaciones.Logs;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;
using Swashbuckle.AspNetCore.SwaggerGen;

[assembly: HostingStartup(typeof(NotificacionesModulo))]

namespace SmartNutriTracker.Web.Modules.Notificaciones;

/// <summary>
/// Equipo 6 – Notificaciones, logs y QA (HU-27, HU-28, HU-29, HU-32). Se registra solo (IHostingStartup).
/// </summary>
public class NotificacionesModulo : IHostingStartup
{
    /// <summary>Roles que pueden enviar notificaciones a estudiantes y forzar la revisión de alertas.</summary>
    public const string RolesPersonal = "Nutricionista,Médico,Admin,Docente";

    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddScoped<INotificacionesService, NotificacionesService>();
            services.AddHostedService<NotificacionesDbSetup>();
            services.AddHostedService<NotificacionesWorker>();

            // HU-29: logs globales de todos los módulos en la base.
            services.AddHttpContextAccessor();
            services.AddSingleton<LogsCola>();
            services.AddSingleton<ILoggerProvider>(sp => new LogsBaseDatosProvider(sp.GetRequiredService<LogsCola>(), sp.GetRequiredService<IHttpContextAccessor>()));
            services.AddHostedService<LogsEscritor>();
            services.AddTransient<IStartupFilter, NotificacionesStartupFilter>();

            // HU-32: Swagger documentado con los comentarios XML de todos los controladores.
            services.PostConfigure<SwaggerGenOptions>(o =>
            {
                var xml = Path.Combine(AppContext.BaseDirectory, typeof(NotificacionesModulo).Assembly.GetName().Name + ".xml");
                if (File.Exists(xml)) o.IncludeXmlComments(xml, includeControllerXmlComments: true);
                o.SwaggerGeneratorOptions.SwaggerDocs.TryGetValue("v1", out var doc);
                if (doc != null)
                    doc.Description = "API REST modular de los 6 equipos. Para probar: 1) POST /api/auth/login con un correo y contraseña, " +
                                      "2) copia el token, 3) botón Authorize → pega el token. Módulos: auth, perfiles, alimentos, menús, evaluaciones, " +
                                      "hábitos, recomendaciones, notificaciones y logs.";
            });
        });
    }
}

/// <summary>Coloca el middleware de logs al inicio del pipeline para ver el código final de cada respuesta.</summary>
public class NotificacionesStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseMiddleware<RegistroPeticionesMiddleware>();
        next(app);
    };
}
