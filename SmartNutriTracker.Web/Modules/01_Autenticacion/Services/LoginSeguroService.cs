using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

public enum EstadoLogin
{
    Exitoso,
    CredencialesInvalidas,
    Bloqueado
}

public record ResultadoLogin(EstadoLogin Estado, Usuario? Usuario = null, bool DebeCambiarPassword = false, DateTime? BloqueadoHastaUtc = null)
{
    public int MinutosRestantes => BloqueadoHastaUtc is null ? 0
        : Math.Max(1, (int)Math.Ceiling((BloqueadoHastaUtc.Value - DateTime.UtcNow).TotalMinutes));
}

public interface ILoginSeguroService
{
    /// <summary>Valida correo y contraseña aplicando bloqueo por intentos y registra auditoría.</summary>
    Task<ResultadoLogin> ValidarAsync(string email, string password, string origen);

    /// <summary>Valida un ingreso con Google ya verificado por Google (correo + sub).</summary>
    Task<ResultadoLogin> ValidarGoogleAsync(string email, string googleId, string origen);

    /// <summary>Cambia la contraseña elegida por la propia persona (deja de exigir el cambio).</summary>
    Task<string?> CambiarPasswordAsync(int usuarioId, string actual, string nueva);

    /// <summary>Marca que la contraseña la asignó otra persona (crear cuenta / restablecer): se exigirá cambiarla.</summary>
    Task MarcarPasswordAsignadaAsync(int usuarioId);

    /// <summary>Quita un bloqueo (lo usa el administrador).</summary>
    Task DesbloquearAsync(int usuarioId);

    Task RegistrarAuditoriaAsync(string email, string? rol, string? equipo, bool exitoso, string origen, string detalle);
}

public class LoginSeguroService : ILoginSeguroService
{
    public const int MaxIntentos = 5;
    public static readonly TimeSpan DuracionBloqueo = TimeSpan.FromMinutes(15);

    private readonly AppDbContext _context;
    private readonly ILogger<LoginSeguroService> _logger;

    public LoginSeguroService(AppDbContext context, ILogger<LoginSeguroService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResultadoLogin> ValidarAsync(string email, string password, string origen)
    {
        var correo = (email ?? string.Empty).Trim().ToLowerInvariant();
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == correo);

        if (usuario == null)
        {
            // Se calcula un hash igual para que el tiempo de respuesta no revele si el correo existe.
            DbInitializer.VerifyPassword(password ?? string.Empty, HashFicticio);
            await RegistrarAuditoriaAsync(correo, null, null, false, origen, "Correo no registrado");
            return new ResultadoLogin(EstadoLogin.CredencialesInvalidas);
        }

        var seguridad = await ObtenerSeguridadAsync(usuario.Id);

        if (seguridad.BloqueadoHastaUtc is { } hasta && hasta > DateTime.UtcNow)
        {
            await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, false, origen, "Intento sobre cuenta bloqueada");
            return new ResultadoLogin(EstadoLogin.Bloqueado, BloqueadoHastaUtc: hasta);
        }

        var claveOk = DbInitializer.VerifyPassword(password ?? string.Empty, usuario.PasswordHash);
        if (!claveOk || !usuario.Activo)
        {
            if (!claveOk)
            {
                seguridad.IntentosFallidos++;
                if (seguridad.IntentosFallidos >= MaxIntentos)
                {
                    seguridad.BloqueadoHastaUtc = DateTime.UtcNow.Add(DuracionBloqueo);
                    seguridad.IntentosFallidos = 0;
                    _logger.LogWarning("[SEGURIDAD] Cuenta bloqueada 15 min por intentos fallidos: {Email}", usuario.Email);
                    await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, false, origen,
                        $"Cuenta bloqueada {DuracionBloqueo.TotalMinutes:0} min tras {MaxIntentos} intentos fallidos");
                    return new ResultadoLogin(EstadoLogin.Bloqueado, BloqueadoHastaUtc: seguridad.BloqueadoHastaUtc);
                }
            }
            await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, false, origen,
                usuario.Activo ? $"Contraseña incorrecta (intento {seguridad.IntentosFallidos} de {MaxIntentos})" : "Cuenta desactivada");
            return new ResultadoLogin(EstadoLogin.CredencialesInvalidas);
        }

        return await ExitoAsync(usuario, seguridad, origen, "Acceso con correo y contraseña");
    }

    public async Task<ResultadoLogin> ValidarGoogleAsync(string email, string googleId, string origen)
    {
        var correo = (email ?? string.Empty).Trim().ToLowerInvariant();

        // Primero por la cuenta de Google ya vinculada; si no, por el correo.
        var vinculada = await _context.SeguridadCuentas.FirstOrDefaultAsync(s => s.GoogleId == googleId);
        var usuario = vinculada != null
            ? await _context.Usuarios.FindAsync(vinculada.UsuarioId)
            : await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == correo);

        if (usuario == null || !usuario.Activo)
        {
            await RegistrarAuditoriaAsync(correo, usuario?.Rol, usuario?.EquipoAsignado, false, origen,
                usuario == null ? "Google: correo sin cuenta en el sistema" : "Google: cuenta desactivada");
            return new ResultadoLogin(EstadoLogin.CredencialesInvalidas);
        }

        var seguridad = await ObtenerSeguridadAsync(usuario.Id);
        if (seguridad.BloqueadoHastaUtc is { } hasta && hasta > DateTime.UtcNow)
        {
            await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, false, origen, "Google: cuenta bloqueada");
            return new ResultadoLogin(EstadoLogin.Bloqueado, BloqueadoHastaUtc: hasta);
        }

        if (seguridad.GoogleId != null && seguridad.GoogleId != googleId)
        {
            await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, false, origen,
                "Google: la cuenta ya está vinculada a otra cuenta de Google");
            return new ResultadoLogin(EstadoLogin.CredencialesInvalidas);
        }
        seguridad.GoogleId = googleId;

        // Google ya verificó a la persona: no se le exige cambiar una contraseña temporal para entrar.
        var resultado = await ExitoAsync(usuario, seguridad, origen, "Acceso con Google");
        return resultado with { DebeCambiarPassword = false };
    }

    private async Task<ResultadoLogin> ExitoAsync(Usuario usuario, SeguridadCuenta seguridad, string origen, string detalle)
    {
        seguridad.IntentosFallidos = 0;
        seguridad.BloqueadoHastaUtc = null;
        seguridad.UltimoAccesoUtc = DateTime.UtcNow;
        var debeCambiar = seguridad.HashElegidoPorUsuario != usuario.PasswordHash;

        await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, true, origen,
            debeCambiar ? detalle + " (debe cambiar la contraseña temporal)" : detalle);
        return new ResultadoLogin(EstadoLogin.Exitoso, usuario, debeCambiar);
    }

    public async Task<string?> CambiarPasswordAsync(int usuarioId, string actual, string nueva)
    {
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null || !usuario.Activo) return "La cuenta no existe o está desactivada.";
        if (!DbInitializer.VerifyPassword(actual ?? string.Empty, usuario.PasswordHash))
            return "La contraseña actual no es correcta.";
        if (actual == nueva) return "La nueva contraseña debe ser distinta de la actual.";
        var error = PoliticaPassword.Validar(nueva, usuario.Email);
        if (error != null) return error;

        usuario.PasswordHash = DbInitializer.HashPassword(nueva);
        var seguridad = await ObtenerSeguridadAsync(usuario.Id);
        seguridad.HashElegidoPorUsuario = usuario.PasswordHash;
        seguridad.UltimoCambioPasswordUtc = DateTime.UtcNow;
        await RegistrarAuditoriaAsync(usuario.Email, usuario.Rol, usuario.EquipoAsignado, true, "Web Razor", "Cambio de contraseña");
        return null;
    }

    public async Task MarcarPasswordAsignadaAsync(int usuarioId)
    {
        var seguridad = await ObtenerSeguridadAsync(usuarioId);
        seguridad.HashElegidoPorUsuario = null;
        seguridad.IntentosFallidos = 0;
        seguridad.BloqueadoHastaUtc = null;
        await _context.SaveChangesAsync();
    }

    public async Task DesbloquearAsync(int usuarioId)
    {
        var seguridad = await ObtenerSeguridadAsync(usuarioId);
        seguridad.IntentosFallidos = 0;
        seguridad.BloqueadoHastaUtc = null;
        await _context.SaveChangesAsync();
    }

    public async Task RegistrarAuditoriaAsync(string email, string? rol, string? equipo, bool exitoso, string origen, string detalle)
    {
        _context.AuditoriasAcceso.Add(new AuditoriaAcceso
        {
            Email = Recortar(string.IsNullOrWhiteSpace(email) ? "(vacío)" : email, 150),
            Rol = rol ?? "Desconocido",
            EquipoAsignado = equipo ?? "No identificado",
            Exitoso = exitoso,
            Origen = Recortar(origen, 50),
            Detalle = Recortar(detalle, 250),
            FechaHora = DateTime.Now
        });
        if (exitoso)
            _logger.LogInformation("[AUDITORÍA] {Origen} | {Email} | {Detalle}", origen, email, detalle);
        else
            _logger.LogWarning("[AUDITORÍA] {Origen} | {Email} | {Detalle}", origen, email, detalle);
        await _context.SaveChangesAsync();
    }

    private async Task<SeguridadCuenta> ObtenerSeguridadAsync(int usuarioId)
    {
        var seguridad = await _context.SeguridadCuentas.FindAsync(usuarioId);
        if (seguridad == null)
        {
            seguridad = new SeguridadCuenta { UsuarioId = usuarioId };
            _context.SeguridadCuentas.Add(seguridad);
        }
        return seguridad;
    }

    private static string Recortar(string s, int max) => s.Length <= max ? s : s[..max];

    private static readonly string HashFicticio = DbInitializer.HashPassword("hash-ficticio-para-tiempo-constante");
}
