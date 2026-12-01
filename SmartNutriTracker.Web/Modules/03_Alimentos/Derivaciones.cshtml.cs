using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos;

/// <summary>Bandeja de derivaciones al médico escolar ("consulta a tu médico").</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class DerivacionesModel : PageModel
{
    private readonly ISeguimientoService _seguimiento;
    public DerivacionesModel(ISeguimientoService seguimiento) => _seguimiento = seguimiento;

    [BindProperty(SupportsGet = true)] public string? Estado { get; set; } = "Pendiente";
    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }
    public List<DerivacionDto> Derivaciones { get; private set; } = new();

    public async Task OnGetAsync()
    {
        if (Estado is not ("Pendiente" or "Atendida" or "Todas")) Estado = "Pendiente";
        Derivaciones = await _seguimiento.DerivacionesAsync(Estado == "Todas" ? null : Estado);
    }

    public async Task<IActionResult> OnPostAtenderAsync(int id, string? nota)
    {
        var actor = new ActorSeguimiento(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0,
            User.FindFirstValue(ClaimTypes.Role) ?? "", User.Identity?.Name ?? "");
        var r = await _seguimiento.AtenderAsync(id, actor, nota);
        if (r.Exito) Mensaje = r.Mensaje; else Error = r.Mensaje;
        return Redirect("/Modules/03_Alimentos/Derivaciones?estado=" + Estado);
    }
}
