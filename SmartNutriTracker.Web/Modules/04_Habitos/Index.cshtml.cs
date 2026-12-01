using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Web.Modules.Habitos;

/// <summary>Entrada del Módulo 04: el estudiante va a "Mi día"; el personal de salud ve la lista de estudiantes.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class IndexModel : HabitosPageBase
{
    public IndexModel(IHabitosService servicio) : base(servicio) { }

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    public List<EstudianteHabitosDto> Estudiantes { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (EsEstudiante) return Redirect("/Modules/04_Habitos/Dia");
        if (!EsPersonalDeSalud) return Redirect("/Account/AccesoDenegado");
        Estudiantes = await Servicio.ListarEstudiantesAsync(Buscar);
        return Page();
    }
}
