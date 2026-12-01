using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

public interface IFotoPerfilService
{
    Task<string?> GuardarAsync(int usuarioId, IFormFile? archivo);
    Task<FotoPerfil?> ObtenerAsync(int usuarioId);
    Task EliminarAsync(int usuarioId);
}

/// <summary>Valida y guarda la foto de perfil (máx. 15 MB, solo JPG, PNG, WEBP o GIF, verificando el contenido real).</summary>
public class FotoPerfilService : IFotoPerfilService
{
    public const long MaxBytes = 15L * 1024 * 1024;

    private readonly AppDbContext _context;

    public FotoPerfilService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<string?> GuardarAsync(int usuarioId, IFormFile? archivo)
    {
        if (archivo == null || archivo.Length == 0) return "Elige una imagen.";
        if (archivo.Length > MaxBytes) return "La imagen supera el máximo de 15 MB.";

        using var ms = new MemoryStream();
        await archivo.CopyToAsync(ms);
        var datos = ms.ToArray();

        // Se revisa la "firma" del archivo, no solo la extensión (evita subir otros archivos renombrados).
        var tipo = DetectarTipo(datos);
        if (tipo == null) return "Formato no permitido. Usa una imagen JPG, PNG, WEBP o GIF.";

        var foto = await _context.FotosPerfil.FindAsync(usuarioId);
        if (foto == null)
        {
            foto = new FotoPerfil { UsuarioId = usuarioId };
            _context.FotosPerfil.Add(foto);
        }
        foto.Datos = datos;
        foto.TipoContenido = tipo;
        foto.TamanoBytes = datos.Length;
        foto.FechaActualizacion = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return null;
    }

    public Task<FotoPerfil?> ObtenerAsync(int usuarioId) =>
        _context.FotosPerfil.AsNoTracking().FirstOrDefaultAsync(f => f.UsuarioId == usuarioId);

    public async Task EliminarAsync(int usuarioId)
    {
        var foto = await _context.FotosPerfil.FindAsync(usuarioId);
        if (foto == null) return;
        _context.FotosPerfil.Remove(foto);
        await _context.SaveChangesAsync();
    }

    private static string? DetectarTipo(byte[] b)
    {
        if (b.Length < 12) return null;
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return "image/gif";
        if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
        return null;
    }
}
