using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Data;

/// <summary>
/// Se ejecuta al iniciar la aplicación (después de DbInitializer).
/// 1) Si la base de datos ya existía antes de agregar este módulo, EnsureCreated() del núcleo NO crea tablas nuevas.
///    Aquí se crean solo las tablas del Equipo 3 que falten (Alimentos, MenusDiarios, MenuDetalles), sin borrar nada.
/// 2) Si el catálogo está vacío, siembra alimentos de ejemplo y 4 menús de demostración.
/// </summary>
public class AlimentosDbSetup : IHostedService
{
    private static readonly string[] TablasModulo = { "Alimentos", "MenusDiarios", "MenuDetalles", "EvaluacionesNutricionales", "ComentariosEstudiantes", "DerivacionesMedicas" };

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AlimentosDbSetup> _logger;

    public AlimentosDbSetup(IServiceProvider serviceProvider, ILogger<AlimentosDbSetup> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            await context.Database.EnsureCreatedAsync(cancellationToken);
            await CrearTablasFaltantesAsync(context, cancellationToken);
            await SembrarAsync(context, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 3] No se pudo preparar la base de datos del módulo de alimentos.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // ------------------------------------------------------------------
    // 1. Tablas
    // ------------------------------------------------------------------

    private async Task CrearTablasFaltantesAsync(AppDbContext context, CancellationToken ct)
    {
        var faltantes = new List<string>();
        foreach (var tabla in TablasModulo)
            if (!await TablaExisteAsync(context, tabla, ct)) faltantes.Add(tabla);

        if (faltantes.Count == 0)
        {
            await AgregarColumnasFaltantesAsync(context, ct);
            return;
        }

        _logger.LogInformation("[EQUIPO 3] Creando tablas faltantes: {Tablas}", string.Join(", ", faltantes));

        // EF genera el script completo del modelo; se ejecutan solo las sentencias de las tablas que faltan.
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

        await AgregarColumnasFaltantesAsync(context, ct);
    }

    /// <summary>
    /// SQLite: si la tabla ya existía con una versión anterior del módulo, agrega las columnas nuevas
    /// (por ejemplo MenusDiarios.PerfilEstudianteId) sin borrar datos.
    /// </summary>
    private async Task AgregarColumnasFaltantesAsync(AppDbContext context, CancellationToken ct)
    {
        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) != true) return;

        var tipos = new[] { typeof(Alimento), typeof(MenuDiario), typeof(MenuDetalle), typeof(EvaluacionNutricional) };
        var conexion = context.Database.GetDbConnection();
        var abrir = conexion.State != ConnectionState.Open;
        if (abrir) await conexion.OpenAsync(ct);
        try
        {
            foreach (var tipo in tipos)
            {
                var entidad = context.Model.FindEntityType(tipo);
                var tabla = entidad?.GetTableName();
                if (entidad is null || tabla is null) continue;

                var existentes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                await using (var cmd = conexion.CreateCommand())
                {
                    cmd.CommandText = $"PRAGMA table_info(\"{tabla}\")";
                    await using var lector = await cmd.ExecuteReaderAsync(ct);
                    while (await lector.ReadAsync(ct)) existentes.Add(lector.GetString(1));
                }

                var objeto = Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(tabla, null);
                foreach (var prop in entidad.GetProperties())
                {
                    var columna = prop.GetColumnName(objeto);
                    if (columna is null || existentes.Contains(columna)) continue;

                    var tipoSql = prop.GetColumnType();
                    var defecto = prop.IsNullable ? "" : tipoSql.Equals("TEXT", StringComparison.OrdinalIgnoreCase) ? " NOT NULL DEFAULT ''" : " NOT NULL DEFAULT 0";
                    var sql = $"ALTER TABLE \"{tabla}\" ADD COLUMN \"{columna}\" {tipoSql}{defecto}";
                    await using var alter = conexion.CreateCommand();
                    alter.CommandText = sql;
                    await alter.ExecuteNonQueryAsync(ct);
                    _logger.LogInformation("[EQUIPO 3] Columna agregada: {Tabla}.{Columna}", tabla, columna);

                    // Versión anterior: los menús se asignaban por Usuarios.Id (EstudianteId). Se pasan a la ficha del Equipo 2.
                    if (tipo == typeof(MenuDiario) && columna == "PerfilEstudianteId" && existentes.Contains("EstudianteId"))
                    {
                        await using var migrar = conexion.CreateCommand();
                        migrar.CommandText = @"UPDATE ""MenusDiarios"" SET ""PerfilEstudianteId"" =
                            (SELECT p.""Id"" FROM ""PerfilesEstudiantes"" p WHERE p.""UsuarioId"" = ""MenusDiarios"".""EstudianteId"" LIMIT 1)
                            WHERE ""EstudianteId"" IS NOT NULL";
                        var n = await migrar.ExecuteNonQueryAsync(ct);
                        _logger.LogInformation("[EQUIPO 3] Menús migrados a la ficha del estudiante: {Cantidad}", n);
                    }
                }
            }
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

    private static async Task<bool> TablaExisteAsync(AppDbContext context, string tabla, CancellationToken ct)
    {
        var esSqlite = context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
        var sql = esSqlite
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tabla"
            : context.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true
                ? "SELECT COUNT(*) FROM information_schema.tables WHERE table_name = @tabla AND table_schema = current_schema()"
                : "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @tabla";

        var conexion = context.Database.GetDbConnection();
        var abrir = conexion.State != ConnectionState.Open;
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

    // ------------------------------------------------------------------
    // 2. Datos semilla
    // ------------------------------------------------------------------

    private async Task SembrarAsync(AppDbContext context, CancellationToken ct)
    {
        var nutricionista = await context.Usuarios.AsNoTracking()
            .Where(u => u.Rol == "Nutricionista").OrderBy(u => u.Id).Select(u => u.Email).FirstOrDefaultAsync(ct);

        // Evaluaciones de ejemplo (solo si hay estudiantes de prueba del Equipo 2 y aún no hay evaluaciones)
        if (!await context.EvaluacionesNutricionales.AnyAsync(ct))
        {
            var perfilesDemo = await context.PerfilesEstudiantes.AsNoTracking()
                .Where(p => p.Documento != null && p.Documento.StartsWith("SEED-E2-")).ToListAsync(ct);
            if (perfilesDemo.Count > 0)
            {
                var evaluaciones = AlimentosSemilla.EvaluacionesDemo(perfilesDemo, nutricionista);
                context.EvaluacionesNutricionales.AddRange(evaluaciones);
                await context.SaveChangesAsync(ct);
                _logger.LogInformation("[EQUIPO 3] Evaluaciones de ejemplo sembradas: {Cantidad}.", evaluaciones.Count);
            }
        }

        if (await context.Alimentos.AnyAsync(ct)) return;

        var alimentos = AlimentosSemilla.Crear();
        context.Alimentos.AddRange(alimentos);
        await context.SaveChangesAsync(ct);
        _logger.LogInformation("[EQUIPO 3] Catálogo inicial sembrado: {Cantidad} alimentos.", alimentos.Count);

        if (await context.MenusDiarios.AnyAsync(ct)) return;

        // Menús de ejemplo asignados a la estudiante con cuenta (ficha del Equipo 2)
        var perfil = await context.PerfilesEstudiantes.AsNoTracking()
            .Where(p => p.UsuarioId != null).OrderBy(p => p.Id).FirstOrDefaultAsync(ct);

        var menus = AlimentosSemilla.MenusDemo(alimentos, perfil?.Id, nutricionista);
        context.MenusDiarios.AddRange(menus);
        await context.SaveChangesAsync(ct);
        _logger.LogInformation("[EQUIPO 3] Menús de demostración sembrados: {Cantidad}.", menus.Count);
    }
}
