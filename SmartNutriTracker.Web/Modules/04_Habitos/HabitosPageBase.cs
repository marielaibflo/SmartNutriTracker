using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Web.Modules.Habitos;

/// <summary>Base de las páginas del módulo: quién es el usuario y qué ficha puede ver.</summary>
public abstract class HabitosPageBase : PageModel
{
    protected readonly IHabitosService Servicio;

    protected HabitosPageBase(IHabitosService servicio)
    {
        Servicio = servicio;
    }

    [Microsoft.AspNetCore.Mvc.TempData] public string? Mensaje { get; set; }
    [Microsoft.AspNetCore.Mvc.TempData] public string? Error { get; set; }

    public bool EsEstudiante => User.IsInRole("Estudiante");
    public bool EsPersonalDeSalud => User.IsInRole("Nutricionista") || User.IsInRole("Médico") || User.IsInRole("Admin");

    protected Actor Yo() => new(
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        User.FindFirstValue(ClaimTypes.Role) ?? "",
        User.FindFirstValue(ClaimTypes.Name) ?? "");

    /// <summary>
    /// Estudiante: siempre su propia ficha (ignora el perfilId de la URL).
    /// Personal de salud: la ficha indicada. Otros roles: ninguna.
    /// </summary>
    protected async Task<int?> ResolverPerfilAsync(int? perfilId)
    {
        if (EsEstudiante) return await Servicio.PerfilDeUsuarioAsync(Yo().UsuarioId);
        return EsPersonalDeSalud ? perfilId : null;
    }
}
