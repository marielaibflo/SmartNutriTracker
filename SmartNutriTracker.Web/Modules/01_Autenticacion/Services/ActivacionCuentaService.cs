using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

public interface IActivacionCuentaService
{
    /// <summary>Genera un código nuevo para la ficha (anula los anteriores). Devuelve el código en claro una sola vez.</summary>
    Task<(string? Codigo, DateTime? ExpiraUtc, string? Error)> GenerarAsync(int perfilEstudianteId, int generadoPorId);

    /// <summary>El estudiante activa su cuenta con su documento (CI) + código.</summary>
    Task<(Usuario? Usuario, string? Error)> ActivarAsync(string documento, string codigo, string email, string password);

    /// <summary>Estado del código vigente de una ficha (para mostrarlo al nutricionista o docente).</summary>
    Task<CodigoActivacion?> VigenteAsync(int perfilEstudianteId);
}

public class ActivacionCuentaService : IActivacionCuentaService
{
    public static readonly TimeSpan Vigencia = TimeSpan.FromDays(7);
    private const int MaxIntentosCodigo = 5;
    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sin 0/O ni 1/I para no confundir

    private readonly AppDbContext _context;
    private readonly ILoginSeguroService _login;

    public ActivacionCuentaService(AppDbContext context, ILoginSeguroService login)
    {
        _context = context;
        _login = login;
    }

    public async Task<(string? Codigo, DateTime? ExpiraUtc, string? Error)> GenerarAsync(int perfilEstudianteId, int generadoPorId)
    {
        var perfil = await _context.PerfilesEstudiantes.FindAsync(perfilEstudianteId);
        if (perfil == null) return (null, null, "La ficha del estudiante no existe.");
        if (perfil.UsuarioId != null) return (null, null, "Este estudiante ya tiene una cuenta activa.");
        if (string.IsNullOrWhiteSpace(perfil.Documento))
            return (null, null, "La ficha no tiene documento (CI). Pide al docente que lo registre: el estudiante lo necesita para activar su cuenta.");

        var anteriores = await _context.CodigosActivacion
            .Where(c => c.PerfilEstudianteId == perfilEstudianteId && c.UsadoUtc == null && c.ExpiraUtc > DateTime.UtcNow)
            .ToListAsync();
        foreach (var c in anteriores) c.ExpiraUtc = DateTime.UtcNow; // se anulan

        var codigo = GenerarCodigo();
        var registro = new CodigoActivacion
        {
            PerfilEstudianteId = perfilEstudianteId,
            CodigoHash = Hash(codigo),
            CreadoUtc = DateTime.UtcNow,
            ExpiraUtc = DateTime.UtcNow.Add(Vigencia),
            GeneradoPorId = generadoPorId
        };
        _context.CodigosActivacion.Add(registro);
        await _context.SaveChangesAsync();
        await _login.RegistrarAuditoriaAsync($"ficha:{perfilEstudianteId}", "Estudiante", null, true, "Web Razor",
            $"Código de activación generado para {perfil.NombreCompleto}");
        return (codigo, registro.ExpiraUtc, null);
    }

    public async Task<(Usuario? Usuario, string? Error)> ActivarAsync(string documento, string codigo, string email, string password)
    {
        const string errorGenerico = "El documento o el código de activación no son válidos, o el código ya venció. Pide uno nuevo a tu nutricionista.";

        var doc = (documento ?? string.Empty).Trim();
        var cod = Normalizar(codigo);
        var correo = (email ?? string.Empty).Trim().ToLowerInvariant();

        if (doc.Length == 0 || cod.Length == 0) return (null, errorGenerico);

        var perfil = await _context.PerfilesEstudiantes.FirstOrDefaultAsync(p => p.Documento != null && p.Documento.Trim() == doc);
        if (perfil == null)
        {
            await _login.RegistrarAuditoriaAsync(correo, "Estudiante", null, false, "Activación", "Documento no encontrado");
            return (null, errorGenerico);
        }

        var vigente = await VigenteAsync(perfil.Id);
        if (vigente == null || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(vigente.CodigoHash), Encoding.ASCII.GetBytes(Hash(cod))))
        {
            if (vigente != null)
            {
                vigente.IntentosFallidos++;
                if (vigente.IntentosFallidos >= MaxIntentosCodigo) vigente.ExpiraUtc = DateTime.UtcNow; // se anula
                await _context.SaveChangesAsync();
            }
            await _login.RegistrarAuditoriaAsync(correo, "Estudiante", null, false, "Activación", $"Código incorrecto para ficha {perfil.Id}");
            return (null, errorGenerico);
        }

        if (perfil.UsuarioId != null) return (null, "Este estudiante ya tiene una cuenta. Inicia sesión.");

        if (correo.Length == 0 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
            return (null, "Escribe un correo válido.");
        if (await _context.Usuarios.AnyAsync(u => u.Email.ToLower() == correo))
            return (null, "Ese correo ya está registrado. Usa otro o inicia sesión.");

        var errorClave = PoliticaPassword.Validar(password, correo);
        if (errorClave != null) return (null, errorClave);

        var usuario = new Usuario
        {
            NombreCompleto = perfil.NombreCompleto,
            Email = correo,
            PasswordHash = DbInitializer.HashPassword(password),
            Rol = "Estudiante",
            EquipoAsignado = "Estudiantes - Perfil y Reportes",
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();

        perfil.UsuarioId = usuario.Id;
        perfil.FechaActualizacion = DateTime.Now;
        vigente.UsadoUtc = DateTime.UtcNow;
        _context.SeguridadCuentas.Add(new SeguridadCuenta
        {
            UsuarioId = usuario.Id,
            HashElegidoPorUsuario = usuario.PasswordHash,
            UltimoCambioPasswordUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        await _login.RegistrarAuditoriaAsync(correo, "Estudiante", usuario.EquipoAsignado, true, "Activación",
            $"Cuenta activada y vinculada a la ficha {perfil.Id}");
        return (usuario, null);
    }

    public Task<CodigoActivacion?> VigenteAsync(int perfilEstudianteId) =>
        _context.CodigosActivacion
            .Where(c => c.PerfilEstudianteId == perfilEstudianteId && c.UsadoUtc == null && c.ExpiraUtc > DateTime.UtcNow)
            .OrderByDescending(c => c.CreadoUtc)
            .FirstOrDefaultAsync();

    private static string GenerarCodigo()
    {
        Span<char> c = stackalloc char[8];
        for (var i = 0; i < c.Length; i++) c[i] = Alfabeto[RandomNumberGenerator.GetInt32(Alfabeto.Length)];
        return $"{new string(c[..4])}-{new string(c[4..])}";
    }

    private static string Normalizar(string? codigo) =>
        new string((codigo ?? string.Empty).ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static string Hash(string codigo) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalizar(codigo))));
}
