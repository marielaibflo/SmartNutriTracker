using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

/// <summary>
/// Genera una COPIA COMPLETA de la base (la de la nube o la local) en un archivo SQLite (.db),
/// que se abre en cualquier computadora sin instalar un servidor (por ejemplo con "DB Browser for SQLite").
/// Copia todas las tablas del sistema con sus Id originales.
/// </summary>
public class RespaldoService
{
    private readonly AppDbContext _origen;
    private readonly ILogger<RespaldoService> _logger;

    public RespaldoService(AppDbContext origen, ILogger<RespaldoService> logger)
    {
        _origen = origen;
        _logger = logger;
    }

    public async Task<string> GenerarSqliteAsync(CancellationToken ct = default)
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"SmartNutriTracker_copia_{DateTime.Now:yyyyMMdd_HHmmss}.db");
        // Sin claves foráneas durante la copia, para poder insertar las tablas en cualquier orden.
        var conexion = new SqliteConnectionStringBuilder { DataSource = ruta, ForeignKeys = false, Pooling = false }.ToString();
        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexion).Options;

        await using (var destino = new AppDbContext(opciones))
        {
            await destino.Database.EnsureCreatedAsync(ct);
            destino.ChangeTracker.AutoDetectChangesEnabled = false;

            var copiar = typeof(RespaldoService).GetMethod(nameof(CopiarTablaAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;
            foreach (var tipo in _origen.Model.GetEntityTypes().Where(t => !t.IsOwned() && t.FindPrimaryKey() != null))
            {
                var n = await (Task<int>)copiar.MakeGenericMethod(tipo.ClrType).Invoke(this, new object[] { destino, ct })!;
                _logger.LogInformation("[RESPALDO] {Tabla}: {Filas} filas", tipo.GetTableName(), n);
            }
        }
        SqliteConnection.ClearAllPools();
        return ruta;
    }

    private async Task<int> CopiarTablaAsync<T>(AppDbContext destino, CancellationToken ct) where T : class
    {
        var filas = await _origen.Set<T>().AsNoTracking().ToListAsync(ct);
        if (filas.Count == 0) return 0;
        destino.Set<T>().AddRange(filas);
        await destino.SaveChangesAsync(ct);
        destino.ChangeTracker.Clear();
        return filas.Count;
    }
}
