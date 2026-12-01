using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Mientras el sistema trabaja en la nube, guarda una copia completa en el archivo SQLite local
/// al arrancar y cada "BaseDeDatos:IntervaloCopiaMinutos" (30 por defecto).
/// </summary>
public class CopiaLocalService : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CopiaLocalService> _logger;

    public CopiaLocalService(IServiceProvider sp, IConfiguration config, IWebHostEnvironment env, ILogger<CopiaLocalService> logger)
    {
        _sp = sp;
        _config = config;
        _env = env;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (EstadoBaseDatos.Modo != "Nube" || !_config.GetValue("BaseDeDatos:CopiaLocal", true)) return;

        var minutos = Math.Max(5, _config.GetValue("BaseDeDatos:IntervaloCopiaMinutos", 30));
        try { await Task.Delay(TimeSpan.FromSeconds(20), ct); } catch (OperationCanceledException) { return; } // deja arrancar el sistema primero

        while (!ct.IsCancellationRequested)
        {
            await CopiarAhoraAsync(ct);
            try { await Task.Delay(TimeSpan.FromMinutes(minutos), ct); } catch (OperationCanceledException) { return; }
        }
    }

    public async Task CopiarAhoraAsync(CancellationToken ct)
    {
        var destino = EstadoBaseDatos.RutaCopia(_config, _env);
        try
        {
            using var scope = _sp.CreateScope();
            var respaldo = scope.ServiceProvider.GetRequiredService<RespaldoService>();
            var temporal = await respaldo.GenerarSqliteAsync(ct);
            File.Copy(temporal, destino, overwrite: true);
            File.Delete(temporal);
            EstadoBaseDatos.UltimaCopia = DateTime.Now;
            EstadoBaseDatos.UltimoError = null;
            _logger.LogInformation("[COPIA LOCAL] Copia de la nube guardada en {Ruta}", destino);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            EstadoBaseDatos.UltimoError = ex.Message;
            _logger.LogWarning(ex, "[COPIA LOCAL] No se pudo actualizar la copia local.");
        }
    }
}
