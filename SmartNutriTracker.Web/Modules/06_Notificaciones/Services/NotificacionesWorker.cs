namespace SmartNutriTracker.Web.Modules.Notificaciones.Services;

/// <summary>
/// HU-28: revisa cada 30 minutos (y al arrancar) los hábitos de los estudiantes para crear
/// las alertas y los recordatorios del día dentro del sistema.
/// </summary>
public class NotificacionesWorker : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(30);
    private readonly IServiceProvider _sp;
    private readonly ILogger<NotificacionesWorker> _logger;

    public NotificacionesWorker(IServiceProvider sp, ILogger<NotificacionesWorker> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(15), ct); } catch (OperationCanceledException) { return; }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var creadas = await scope.ServiceProvider.GetRequiredService<INotificacionesService>().GenerarAsync(DateTime.Now, ct);
                if (creadas > 0) _logger.LogInformation("[EQUIPO 6] {Creadas} notificaciones nuevas.", creadas);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[EQUIPO 6] No se pudieron generar las alertas y recordatorios.");
            }
            try { await Task.Delay(Intervalo, ct); } catch (OperationCanceledException) { break; }
        }
    }
}
