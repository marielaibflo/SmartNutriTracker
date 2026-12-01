using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Menus;

/// <summary>HU-17: vista del menú con el valor total y la verificación de si es saludable.</summary>
/// Nutricionista y Admin ven cualquier menú; el estudiante solo los que tiene asignados (solo lectura).
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura + ",Estudiante")]
public class DetalleModel : PageModel
{
    private readonly IMenuService _service;
    private readonly IEvaluacionService _evaluaciones;

    public DetalleModel(IMenuService service, IEvaluacionService evaluaciones)
    {
        _service = service;
        _evaluaciones = evaluaciones;
    }

    public MenuReadDto Menu { get; private set; } = new();
    public bool SoloLectura { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var menu = await _service.ObtenerAsync(id);
        if (menu is null) return NotFound();

        if (User.IsInRole("Estudiante") && !User.IsInRole("Nutricionista") && !User.IsInRole("Médico") && !User.IsInRole("Admin"))
        {
            var usuarioId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : 0;
            var perfil = await _evaluaciones.ObtenerPerfilPorUsuarioAsync(usuarioId);
            if (perfil is null || menu.PerfilEstudianteId != perfil.Id) return Forbid();
            SoloLectura = true;
        }

        Menu = menu;
        return Page();
    }
}
