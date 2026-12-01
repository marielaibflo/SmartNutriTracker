using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

/// <summary>Mi perfil (todos los roles): ver mis datos y subir/cambiar/quitar mi foto de perfil (máx. 15 MB).</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
[RequestSizeLimit(FotoPerfilService.MaxBytes + 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = FotoPerfilService.MaxBytes + 1024 * 1024)]
public class MiPerfilModel : PageModel
{
    private readonly IFotoPerfilService _fotos;
    private readonly AppDbContext _context;

    public MiPerfilModel(IFotoPerfilService fotos, AppDbContext context)
    {
        _fotos = fotos;
        _context = context;
    }

    public Usuario Usuario { get; private set; } = new();
    public bool TieneFoto { get; private set; }
    public long Version { get; private set; }

    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }

    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> OnGetAsync()
    {
        var u = await _context.Usuarios.FindAsync(MiId);
        if (u == null) return Redirect("/Account/Logout");
        Usuario = u;
        var foto = await _fotos.ObtenerAsync(MiId);
        TieneFoto = foto != null;
        Version = foto?.FechaActualizacion.Ticks ?? 0;
        return Page();
    }

    public async Task<IActionResult> OnPostFotoAsync(IFormFile? foto)
    {
        var error = await _fotos.GuardarAsync(MiId, foto);
        if (error != null) Error = error; else Mensaje = "Tu foto de perfil se actualizó.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostQuitarFotoAsync()
    {
        await _fotos.EliminarAsync(MiId);
        Mensaje = "Quitaste tu foto de perfil.";
        return RedirectToPage();
    }
}
