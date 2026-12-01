using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Estudiantes;

/// <summary>Estudiantes que atiende el nutricionista (fichas del Equipo 2) con su última evaluación.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class IndexModel : PageModel
{
    private readonly IEvaluacionService _service;

    public IndexModel(IEvaluacionService service)
    {
        _service = service;
    }

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    /// <summary>sin-evaluar, borrador, delgadez, normal, exceso</summary>
    [BindProperty(SupportsGet = true)] public string? Filtro { get; set; }

    public List<EstudianteNutricionDto> Todos { get; private set; } = new();
    public List<EstudianteNutricionDto> Estudiantes { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Todos = await _service.ListarEstudiantesAsync(null);
        var lista = string.IsNullOrWhiteSpace(Buscar) ? Todos : await _service.ListarEstudiantesAsync(Buscar);

        Estudiantes = Filtro switch
        {
            "sin-evaluar" => lista.Where(e => e.UltimaEvaluacionId == null).ToList(),
            "pendientes" => lista.Where(e => e.UltimaEvaluacionId == null || e.EstadoEvaluacion == "Borrador").ToList(),
            "borrador" => lista.Where(e => e.EstadoEvaluacion == "Borrador").ToList(),
            "delgadez" => lista.Where(e => e.EstadoNutricional is "Delgadez" or "Delgadez severa").ToList(),
            "normal" => lista.Where(e => e.EstadoNutricional == "Normal").ToList(),
            "exceso" => lista.Where(e => e.EstadoNutricional is "Sobrepeso" or "Obesidad").ToList(),
            _ => lista
        };
    }

    public int Contar(string filtro) => filtro switch
    {
        "sin-evaluar" => Todos.Count(e => e.UltimaEvaluacionId == null),
        "pendientes" => Todos.Count(e => e.UltimaEvaluacionId == null || e.EstadoEvaluacion == "Borrador"),
        "borrador" => Todos.Count(e => e.EstadoEvaluacion == "Borrador"),
        "delgadez" => Todos.Count(e => e.EstadoNutricional is "Delgadez" or "Delgadez severa"),
        "normal" => Todos.Count(e => e.EstadoNutricional == "Normal"),
        "exceso" => Todos.Count(e => e.EstadoNutricional is "Sobrepeso" or "Obesidad"),
        _ => Todos.Count
    };

    public string Url(string? filtro)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(Buscar)) q.Add("buscar=" + Uri.EscapeDataString(Buscar));
        if (!string.IsNullOrWhiteSpace(filtro)) q.Add("filtro=" + filtro);
        return "/Modules/03_Alimentos/Estudiantes" + (q.Count > 0 ? "?" + string.Join("&", q) : "");
    }
}
