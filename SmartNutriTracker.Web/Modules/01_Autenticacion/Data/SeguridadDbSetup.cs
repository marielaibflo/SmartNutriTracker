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

    /// <summary>Archivo de un solo uso para devolver cuentas a la contraseña por defecto (ver RestablecerCuentasAsync).</summary>
    public const string ArchivoRestablecer = "restablecer-admin.txt";
    public const string EmailAdminPrincipal = "equipo1.admin@innovare.edu.bo";

    private readonly IServiceProvider _sp;
    private readonly ILogger<SeguridadDbSetup> _logger;
    private readonly IWebHostEnvironment _env;

    public SeguridadDbSetup(IServiceProvider sp, ILogger<SeguridadDbSetup> logger, IWebHostEnvironment env)
    {
        _sp = sp;
        _logger = logger;
        _env = env;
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

        await RestablecerCuentasAsync(context, ct);
    }

    /// <summary>
    /// Recuperación de acceso: si existe el archivo restablecer-admin.txt junto al proyecto, al iniciar
    /// devuelve las cuentas indicadas (una por línea; vacío = el Admin principal) a la contraseña por defecto
    /// Innovare2026*, las desbloquea y les devuelve el rol Admin si eran administradoras. Luego borra el archivo.
    /// Solo lo puede usar quien tiene acceso a los archivos del servidor, no los usuarios de la página.
    /// </summary>
    private async Task RestablecerCuentasAsync(AppDbContext context, CancellationToken ct)
    {
        var archivo = Path.Combine(_env.ContentRootPath, ArchivoRestablecer);
        if (!File.Exists(archivo)) return;
        try
        {
            var correos = (await File.ReadAllLinesAsync(archivo, ct))
                .Select(l => l.Trim().ToLowerInvariant())
                .Where(l => l.Contains('@') && !l.StartsWith('#'))
                .Distinct().ToList();
            if (correos.Count == 0) correos.Add(EmailAdminPrincipal);

            var hash = DbInitializer.HashPassword(DbInitializer.DefaultSeedPassword);
            foreach (var correo in correos)
            {
                var usuario = await context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == correo, ct);
                if (usuario == null)
                {
                    _logger.LogWarning("[EQUIPO 1] Restablecer: no existe la cuenta {Correo}.", correo);
                    continue;
                }
                usuario.PasswordHash = hash;
                usuario.Activo = true;
                if (correo == EmailAdminPrincipal) usuario.Rol = "Admin";

                var seguridad = await context.SeguridadCuentas.FirstOrDefaultAsync(x => x.UsuarioId == usuario.Id, ct);
                if (seguridad == null)
                {
                    seguridad = new SeguridadCuenta { UsuarioId = usuario.Id };
                    context.SeguridadCuentas.Add(seguridad);
                }
                seguridad.IntentosFallidos = 0;
                seguridad.BloqueadoHastaUtc = null;
                seguridad.HashElegidoPorUsuario = hash;   // no se le exige cambiarla al entrar
                seguridad.UltimoCambioPasswordUtc = DateTime.UtcNow;
                _logger.LogWarning("[EQUIPO 1] Contraseña de {Correo} restablecida a la contraseña por defecto.", correo);
            }
            await context.SaveChangesAsync(ct);
            File.Delete(archivo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 1] No se pudieron restablecer las cuentas indicadas en {Archivo}.", ArchivoRestablecer);
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
