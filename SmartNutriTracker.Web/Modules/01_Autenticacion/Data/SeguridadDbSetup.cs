using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Data;

/// <summary>
/// Al iniciar: crea las tablas de seguridad si faltan y registra las cuentas semilla de demostración
/// (contraseña Innovare2026*) como "contraseña elegida", para que no se les exija cambiarla en las demos.
/// Cualquier otra cuenta creada por un administrador o docente deberá cambiar su contraseña al entrar.
/// </summary>
public class SeguridadDbSetup : IHostedService
{
    private static readonly string[] Tablas = { "SeguridadCuentas", "CodigosActivacion", "FotosPerfil" };

    private readonly IServiceProvider _sp;
    private readonly ILogger<SeguridadDbSetup> _logger;

    public SeguridadDbSetup(IServiceProvider sp, ILogger<SeguridadDbSetup> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = _sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            await context.Database.EnsureCreatedAsync(ct);
            var creadas = await EsquemaIncremental.CrearTablasFaltantesAsync(context, Tablas, ct);
            if (creadas.Count > 0) _logger.LogInformation("[EQUIPO 1] Tablas de seguridad creadas: {Tablas}", string.Join(", ", creadas));

            // Cuenta de demostración del rol Médico (ve estudiantes en solo lectura y recibe derivaciones).
            if (!await context.Usuarios.AnyAsync(u => u.Rol == "Médico", ct))
            {
                context.Usuarios.Add(new Core.Models.Usuario
                {
                    NombreCompleto = "Dr. Andrés Quispe (Médico escolar)",
                    Email = "medico.demo@innovare.edu.bo",
                    PasswordHash = DbInitializer.HashPassword(DbInitializer.DefaultSeedPassword),
                    Rol = "Médico",
                    EquipoAsignado = "Salud escolar",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow
                });
                await context.SaveChangesAsync(ct);
                _logger.LogInformation("[EQUIPO 1] Cuenta de demostración del rol Médico creada.");
            }

            var conRegistro = await context.SeguridadCuentas.Select(s => s.UsuarioId).ToListAsync(ct);
            var sinRegistro = await context.Usuarios.Where(u => !conRegistro.Contains(u.Id)).ToListAsync(ct);
            var marcadas = 0;
            foreach (var u in sinRegistro.Where(u => DbInitializer.VerifyPassword(DbInitializer.DefaultSeedPassword, u.PasswordHash)))
            {
                context.SeguridadCuentas.Add(new SeguridadCuenta { UsuarioId = u.Id, HashElegidoPorUsuario = u.PasswordHash });
                marcadas++;
            }
            if (marcadas > 0)
            {
                await context.SaveChangesAsync(ct);
                _logger.LogInformation("[EQUIPO 1] Cuentas de demostración registradas en seguridad: {N}", marcadas);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 1] No se pudo preparar la seguridad de cuentas.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
