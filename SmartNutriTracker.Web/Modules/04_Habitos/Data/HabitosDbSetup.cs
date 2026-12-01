using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.Habitos.Data;

/// <summary>Crea las tablas del Módulo 04 si la base ya existía (local o en la nube) sin borrar datos.</summary>
public class HabitosDbSetup : IHostedService
{
    private static readonly string[] Tablas = { "RegistrosHabitos", "ConsumosAlimentos", "MetasHabitos" };
    private readonly IServiceProvider _sp;
    private readonly ILogger<HabitosDbSetup> _logger;

    public HabitosDbSetup(IServiceProvider sp, ILogger<HabitosDbSetup> logger)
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
            if (creadas.Count > 0) _logger.LogInformation("[EQUIPO 4] Tablas creadas: {Tablas}", string.Join(", ", creadas));
            await HabitosSemilla.SembrarAsync(db, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 4] No se pudieron preparar las tablas de hábitos.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
