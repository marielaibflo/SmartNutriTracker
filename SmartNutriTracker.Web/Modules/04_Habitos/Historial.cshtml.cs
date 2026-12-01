using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Web.Modules.Habitos;

/// <summary>
/// HU-21: historial de hábitos con tendencias (mejoras o retrocesos).
/// El personal de salud además asigna aquí las metas diarias del estudiante.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Estudiante,Nutricionista,Médico,Admin")]
public class HistorialModel : HabitosPageBase
{
    public HistorialModel(IHabitosService servicio) : base(servicio) { }

    [BindProperty(SupportsGet = true)] public int? PerfilId { get; set; }
    [BindProperty(SupportsGet = true)] public int Dias { get; set; } = 30;
    [BindProperty] public MetasInputDto Metas { get; set; } = new();

    public HistorialHabitosDto Historial { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return EsEstudiante ? Redirect("/Modules/03_Alimentos/MiNutricion") : NotFound();
        PerfilId = perfil;
        var r = await Servicio.HistorialAsync(perfil.Value, Dias);
        if (!r.Exito) return NotFound();
        Historial = r.Datos!;
        Dias = Historial.Dias;
        Metas = Historial.Metas;
        return Page();
    }

    public async Task<IActionResult> OnPostMetasAsync()
    {
        if (!EsPersonalDeSalud || PerfilId == null) return Forbid();
        if (!ModelState.IsValid)
        {
            Error = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m)) ?? "Revisa las metas.";
            return Redirect($"/Modules/04_Habitos/Historial?perfilId={PerfilId}#metas");
        }
        var r = await Servicio.GuardarMetasAsync(PerfilId.Value, Metas, Yo());
        if (r.Exito) Mensaje = "Metas guardadas. El estudiante las verá en su registro diario."; else Error = r.Mensaje;
        return Redirect($"/Modules/04_Habitos/Historial?perfilId={PerfilId}#metas");
    }

    public async Task<IActionResult> OnPostRestablecerMetasAsync()
    {
        if (!EsPersonalDeSalud || PerfilId == null) return Forbid();
        var r = await Servicio.RestablecerMetasAsync(PerfilId.Value);
        if (r.Exito) Mensaje = r.Mensaje; else Error = r.Mensaje;
        return Redirect($"/Modules/04_Habitos/Historial?perfilId={PerfilId}#metas");
    }
}
