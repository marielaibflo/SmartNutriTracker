using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// EnsureCreated() no agrega tablas nuevas a una base que ya existe (SQLite local o Azure SQL).
/// Este ayudante crea solo las tablas indicadas que falten, usando el script que genera EF, sin borrar datos.
/// </summary>
public static class EsquemaIncremental
{
    /// <summary>
    /// Base nueva en la nube: Supabase ya trae tablas propias (esquemas auth, storage...), por eso
    /// EnsureCreated() cree que la base "ya existe" y no crea nada. Si falta la tabla Usuarios en
    /// nuestro esquema, se crean todas las tablas del modelo. Llamar antes de DbInitializer.
    /// </summary>
    public static async Task PrepararBaseNuevaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (EsSqlite(context)) return; // SQLite: EnsureCreated funciona normal

        await context.Database.EnsureCreatedAsync();
        if (!await TablaExisteAsync(context, "Usuarios"))
        {
            var creador = context.GetService<IRelationalDatabaseCreator>();
            await creador.CreateTablesAsync();
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("EsquemaIncremental")
                .LogInformation("[BASE DE DATOS] Tablas del sistema creadas en la base de la nube.");
        }
        await ProtegerTablasAsync(context);
    }

    /// <summary>
    /// Supabase publica una API web del proyecto: sin "Row Level Security" cualquiera con la clave pública
    /// podría leer las tablas. Se activa RLS en todas las tablas del esquema public (no afecta al sistema,
    /// que se conecta como dueño de las tablas). Es idempotente: se puede ejecutar en cada arranque.
    /// </summary>
    public static async Task ProtegerTablasAsync(AppDbContext context)
    {
        if (!EsPostgres(context)) return;
        try
        {
            await context.Database.ExecuteSqlRawAsync(@"
DO $$
DECLARE t record;
BEGIN
  FOR t IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND NOT rowsecurity LOOP
    EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', t.tablename);
  END LOOP;
END $$;");
        }
        catch (Exception)
        {
            // Si el usuario de conexión no tiene permiso, el sistema sigue funcionando igual.
        }
    }

    private static bool EsSqlite(AppDbContext context) =>
        context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;

    private static bool EsPostgres(AppDbContext context) =>
        context.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;

    public static async Task<List<string>> CrearTablasFaltantesAsync(AppDbContext context, IEnumerable<string> tablas, CancellationToken ct = default)
    {
        var faltantes = new List<string>();
        foreach (var tabla in tablas)
            if (!await TablaExisteAsync(context, tabla, ct)) faltantes.Add(tabla);
        if (faltantes.Count == 0) return faltantes;

        var script = context.Database.GenerateCreateScript();
        var sentencias = Regex.Split(script, @";\s*\r?\n|\r?\nGO\s*\r?\n")
            .Select(s => s.Trim())
            .Where(s => s.Length > 0);

        foreach (var sentencia in sentencias)
        {
            var tabla = TablaDeSentencia(sentencia);
            if (tabla is null || !faltantes.Contains(tabla, StringComparer.OrdinalIgnoreCase)) continue;
            await context.Database.ExecuteSqlRawAsync(sentencia, ct);
        }
        await ProtegerTablasAsync(context); // las tablas nuevas también quedan protegidas en Supabase
        return faltantes;
    }

    public static async Task<bool> TablaExisteAsync(AppDbContext context, string tabla, CancellationToken ct = default)
    {
        var sql = EsSqlite(context)
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tabla"
            : EsPostgres(context)
                ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_name = @tabla AND table_schema = current_schema()"
                : "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @tabla";

        var conexion = context.Database.GetDbConnection();
        var abrir = conexion.State != System.Data.ConnectionState.Open;
        if (abrir) await conexion.OpenAsync(ct);
        try
        {
            await using var cmd = conexion.CreateCommand();
            cmd.CommandText = sql;
            var p = cmd.CreateParameter();
            p.ParameterName = "@tabla";
            p.Value = tabla;
            cmd.Parameters.Add(p);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) > 0;
        }
        finally
        {
            if (abrir) await conexion.CloseAsync();
        }
    }

    private static string? TablaDeSentencia(string sql)
    {
        var crearTabla = Regex.Match(sql, @"^CREATE TABLE\s+(?:\[?dbo\]?\.)?[""\[]?(\w+)[""\]]?", RegexOptions.IgnoreCase);
        if (crearTabla.Success) return crearTabla.Groups[1].Value;
        var crearIndice = Regex.Match(sql, @"^CREATE\s+(?:UNIQUE\s+)?INDEX\s+.+?\s+ON\s+(?:\[?dbo\]?\.)?[""\[]?(\w+)[""\]]?", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return crearIndice.Success ? crearIndice.Groups[1].Value : null;
    }
}
