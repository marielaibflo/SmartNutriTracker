using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Notificaciones.Models;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Logs;

/// <summary>HU-29: guarda los logs de la cola en la tabla LogsSistema (en lotes) y borra los de más de 30 días.</summary>
public class LogsEscritor : BackgroundService
{
    public const int DiasRetencion = 30;
    private readonly LogsCola _cola;
    private readonly IServiceProvider _sp;
    private DateTime _ultimaLimpieza = DateTime.MinValue;

    public LogsEscritor(LogsCola cola, IServiceProvider sp)
    {
        _cola = cola;
        _sp = sp;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        LogsCola.Escribiendo.Value = true; // nada de lo que haga este servicio vuelve a la cola
        await Task.Delay(TimeSpan.FromSeconds(5), ct).ContinueWith(_ => { }, CancellationToken.None);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await _cola.Lector.WaitToReadAsync(ct)) break;
                await Task.Delay(TimeSpan.FromSeconds(2), ct); // junta un lote
                var lote = new List<LogSistema>();
                while (lote.Count < 200 && _cola.Lector.TryRead(out var log)) lote.Add(log);
                if (lote.Count == 0) continue;

                using var scope = _sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.LogsSistema.AddRange(lote);
                await db.SaveChangesAsync(ct);

                if (DateTime.Now - _ultimaLimpieza > TimeSpan.FromHours(12))
                {
                    _ultimaLimpieza = DateTime.Now;
                    var limite = DateTime.Now.AddDays(-DiasRetencion);
                    await db.LogsSistema.Where(l => l.Fecha < limite).ExecuteDeleteAsync(ct);
                }
            }
            catch (OperationCanceledException) { break; }
            catch
            {
                // Sin base (o sin tabla todavía): se descarta el lote; el log de consola sigue funcionando.
                try { await Task.Delay(TimeSpan.FromSeconds(10), ct); } catch (OperationCanceledException) { break; }
            }
        }
    }
}
