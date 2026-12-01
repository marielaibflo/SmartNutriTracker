using System.Data.Common;
using System.Net.Sockets;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Nube + copia local:
/// - Normalmente el sistema trabaja en Supabase (nube) y guarda una copia automática en un archivo SQLite local.
/// - Si al arrancar no hay conexión con la nube, arranca con esa copia local (modo sin conexión).
///   Lo que se guarde en modo sin conexión queda solo en la copia local: NO se sube luego a la nube.
/// </summary>
public static class EstadoBaseDatos
{
    /// <summary>"Nube", "Local" (Proveedor = Sqlite) o "SinConexion" (no hubo nube y se usa la copia).</summary>
    public static string Modo { get; set; } = "Local";

    /// <summary>Hora de la última copia local hecha desde la nube (o fecha del archivo de copia).</summary>
    public static DateTime? UltimaCopia { get; set; }

    public static string? UltimoError { get; set; }

    public static bool SinConexion => Modo == "SinConexion";

    /// <summary>Ruta del archivo de copia local (por defecto SmartNutriTracker.db en la carpeta del proyecto).</summary>
    public static string RutaCopia(IConfiguration c, IWebHostEnvironment env)
    {
        var archivo = c["BaseDeDatos:ArchivoCopiaLocal"];
        if (string.IsNullOrWhiteSpace(archivo)) archivo = "SmartNutriTracker.db";
        return Path.IsPathRooted(archivo) ? archivo : Path.Combine(env.ContentRootPath, archivo);
    }

    /// <summary>Prueba rápida (sin abrir sesión) de que el servidor de la nube responde.</summary>
    public static bool NubeDisponible(string? cadenaConexion, int segundos = 6)
    {
        if (string.IsNullOrWhiteSpace(cadenaConexion)) return false;
        try
        {
            var b = new DbConnectionStringBuilder { ConnectionString = cadenaConexion };
            var host = b.TryGetValue("Host", out var h) ? h?.ToString() : b.TryGetValue("Server", out var s) ? s?.ToString() : null;
            var puerto = b.TryGetValue("Port", out var p) && int.TryParse(p?.ToString(), out var n) ? n : 5432;
            if (string.IsNullOrWhiteSpace(host)) return false;

            using var cliente = new TcpClient();
            return cliente.ConnectAsync(host, puerto).Wait(TimeSpan.FromSeconds(segundos)) && cliente.Connected;
        }
        catch
        {
            return false;
        }
    }
}
