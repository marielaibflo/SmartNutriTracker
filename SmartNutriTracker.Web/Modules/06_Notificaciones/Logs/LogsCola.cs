using System.Threading.Channels;
using SmartNutriTracker.Web.Modules.Notificaciones.Models;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Logs;

/// <summary>
/// HU-29: cola en memoria de logs pendientes de guardar. Los registros se escriben en la base en lotes
/// (LogsEscritor) para no hacer más lenta cada petición.
/// </summary>
public class LogsCola
{
    private readonly Channel<LogSistema> _canal = Channel.CreateBounded<LogSistema>(new BoundedChannelOptions(5000)
    {
        FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true
    });

    /// <summary>Verdadero mientras el escritor guarda: evita registrar sus propios logs (bucle infinito).</summary>
    public static readonly AsyncLocal<bool> Escribiendo = new();

    public ChannelReader<LogSistema> Lector => _canal.Reader;

    public void Agregar(LogSistema log)
    {
        if (Escribiendo.Value) return;
        log.Mensaje = Cortar(log.Mensaje, 1000);
        log.Categoria = Cortar(log.Categoria, 150);
        log.Ruta = log.Ruta is null ? null : Cortar(log.Ruta, 300);
        log.Usuario = log.Usuario is null ? null : Cortar(log.Usuario, 150);
        log.Excepcion = log.Excepcion is null ? null : Cortar(log.Excepcion, 4000);
        _canal.Writer.TryWrite(log);
    }

    private static string Cortar(string t, int max) => t.Length <= max ? t : t[..max];
}
