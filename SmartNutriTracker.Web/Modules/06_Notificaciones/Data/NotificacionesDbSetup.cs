using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Data;

/// <summary>Crea las tablas del Módulo 06 si la base ya existía (local o en la nube) sin borrar datos.</summary>
public class NotificacionesDbSetup : IHostedService
{
    private static readonly string[] Tablas = { "Notificaciones", "LogsSistema" };
    private readonly IServiceProvider _sp;
    private readonly ILogger<NotificacionesDbSetup> _logger;

    public NotificacionesDbSetup(IServiceProvider sp, ILogger<NotificacionesDbSetup> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync(ct);
            var creadas = await EsquemaIncremental.CrearTablasFaltantesAsync(db, Tablas, ct);
            if (creadas.Count > 0) _logger.LogInformation("[EQUIPO 6] Tablas creadas: {Tablas}", string.Join(", ", creadas));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 6] No se pudieron preparar las tablas de notificaciones.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
