using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Controllers;

/// <summary>
/// Fotos de perfil. Cualquier usuario con sesión puede VER la foto de cualquier otro (todos los roles).
/// Si no tiene foto, se devuelve un avatar con sus iniciales.
/// </summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(AuthenticationSchemes = "Cookies,Bearer")]
public class FotosController : ControllerBase
{
    private readonly IFotoPerfilService _fotos;
    private readonly AppDbContext _context;

    public FotosController(IFotoPerfilService fotos, AppDbContext context)
    {
        _fotos = fotos;
        _context = context;
    }

    /// <summary>GET /api/usuarios/{id}/foto → imagen de perfil (o avatar con iniciales).</summary>
    [HttpGet("{id:int}/foto")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.Client, NoStore = false)]
    public async Task<IActionResult> Foto(int id)
    {
        var foto = await _fotos.ObtenerAsync(id);
        if (foto != null)
        {
            var etag = $"\"{foto.UsuarioId}-{foto.FechaActualizacion.Ticks}\"";
            if (Request.Headers.IfNoneMatch.ToString() == etag) return StatusCode(304);
            Response.Headers.ETag = etag;
            Response.Headers.CacheControl = "private, max-age=60";
            return File(foto.Datos, foto.TipoContenido);
        }

        var nombre = await _context.Usuarios.Where(u => u.Id == id).Select(u => u.NombreCompleto).FirstOrDefaultAsync() ?? "?";
        Response.Headers.CacheControl = "private, max-age=60";
        return Content(AvatarIniciales(nombre, id), "image/svg+xml");
    }

    /// <summary>SVG con las iniciales del nombre (sin títulos como "Lic." o "Ing.").</summary>
    public static string AvatarIniciales(string nombre, int semilla)
    {
        var palabras = nombre.Split(new[] { ' ', '(' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.EndsWith('.') && char.IsLetter(p[0])).Take(2).ToList();
        var iniciales = string.Concat(palabras.Select(p => char.ToUpperInvariant(p[0])));
        if (iniciales.Length == 0) iniciales = "?";
        var colores = new[] { "#059669", "#0284c7", "#7c3aed", "#db2777", "#ea580c", "#0d9488", "#4f46e5" };
        var color = colores[Math.Abs(semilla) % colores.Length];
        return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><rect width='100' height='100' fill='{color}'/>" +
               $"<text x='50' y='50' dy='.35em' text-anchor='middle' font-family='Arial,sans-serif' font-size='40' font-weight='700' fill='#fff'>{WebUtility.HtmlEncode(iniciales)}</text></svg>";
    }
}
