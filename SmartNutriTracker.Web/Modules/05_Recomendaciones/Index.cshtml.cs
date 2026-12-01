using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Web.Modules.Recomendaciones;

/// <summary>
/// Motor de Recomendaciones Nutricionales (HU-23 a HU-26).
/// Estudiante: su propio menú recomendado según el diagnóstico y objetivo de su nutricionista.
/// Personal de salud: elige un estudiante real o usa la calculadora libre, y puede asignar el menú.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Estudiante,Nutricionista,Médico,Admin")]
public class IndexModel : PageModel
{
    private readonly IRecomendacionesService _servicio;

    public IndexModel(IRecomendacionesService servicio)
    {
        _servicio = servicio;
    }

    [BindProperty(SupportsGet = true)] public int? PerfilId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Modo { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Fecha { get; set; }
    [BindProperty(SupportsGet = true)] public int Opcion { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public PerfilCalculoDto Calc { get; set; } = new() { PesoKg = 52, TallaCm = 158, EdadAnios = 14, Sexo = "Femenino", NivelActividad = "Ligero", Objetivo = "Mantener peso" };

    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }

    public bool EsEstudiante => User.IsInRole("Estudiante");
    public bool EsCalculadora => !EsEstudiante && Modo == "calculadora";
    public List<EstudianteRecomendacionDto> Estudiantes { get; private set; } = new();
    public MenuRecomendadoDto? Resultado { get; private set; }
    public string? ErrorCalculo { get; private set; }
    public DateTime FechaMenu => (Fecha ?? DateTime.Today).Date;

    public async Task<IActionResult> OnGetAsync()
    {
        Opcion = Math.Clamp(Opcion, 1, 99);
        if (EsEstudiante)
        {
            var propio = await _servicio.PerfilDeUsuarioAsync(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0);
            if (propio == null) return Redirect("/Modules/03_Alimentos/MiNutricion");
            PerfilId = propio;
        }
        else
        {
            Estudiantes = await _servicio.EstudiantesAsync();
            if (!EsCalculadora && PerfilId == null && Estudiantes.Count > 0) PerfilId = Estudiantes[0].PerfilEstudianteId;
        }

        if (EsCalculadora)
        {
            if (Request.Query.ContainsKey("Calc.PesoKg"))
            {
                var r = await _servicio.RecomendarLibreAsync(Calc, Opcion);
                if (r.Exito) Resultado = r.Datos; else ErrorCalculo = r.Mensaje;
            }
        }
        else if (PerfilId != null)
        {
            var r = await _servicio.RecomendarEstudianteAsync(PerfilId.Value, FechaMenu, Opcion);
            if (!r.Exito) return NotFound();
            Resultado = r.Datos;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsignarAsync()
    {
        if (EsEstudiante || PerfilId == null) return Forbid();
        var r = await _servicio.AsignarAsync(PerfilId.Value, FechaMenu, Opcion, User.FindFirstValue(ClaimTypes.Email) ?? "Nutricionista");
        if (r.Exito) Mensaje = r.Mensaje + " El estudiante ya lo ve en \"Mis menús\"."; else Error = r.Mensaje;
        return Redirect($"/Modules/05_Recomendaciones?perfilId={PerfilId}&fecha={FechaMenu:yyyy-MM-dd}&opcion={Opcion}");
    }

    public string UrlOpcion(int opcion)
    {
        if (EsCalculadora)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return $"?modo=calculadora&Calc.PesoKg={Calc.PesoKg.ToString(inv)}&Calc.TallaCm={Calc.TallaCm.ToString(inv)}&Calc.EdadAnios={Calc.EdadAnios}" +
                   $"&Calc.Sexo={Uri.EscapeDataString(Calc.Sexo)}&Calc.NivelActividad={Uri.EscapeDataString(Calc.NivelActividad)}&Calc.Objetivo={Uri.EscapeDataString(Calc.Objetivo)}&opcion={opcion}";
        }
        return $"?{(EsEstudiante ? "" : $"perfilId={PerfilId}&")}fecha={FechaMenu:yyyy-MM-dd}&opcion={opcion}";
    }
}
