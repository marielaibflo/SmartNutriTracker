using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos;

/// <summary>
/// "Mi nutrición" del estudiante: SOLO LECTURA de su diagnóstico, sus hábitos y sus menús.
/// Los datos los registra el nutricionista; el estudiante solo edita su perfil personal en el módulo 02.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Estudiante")]
public class MiNutricionModel : PageModel
{
    private readonly INutricionEstudianteService _service;
    private readonly ISeguimientoService _seguimiento;

    public MiNutricionModel(INutricionEstudianteService service, ISeguimientoService seguimiento)
    {
        _service = service;
        _seguimiento = seguimiento;
    }

    public MiNutricionDto? Ficha { get; private set; }
    public SeguimientoVistaDto? Seguimiento { get; private set; }
    [TempData] public string? AvisoSeguimiento { get; set; }
    [TempData] public string? ErrorSeguimiento { get; set; }

    private ActorSeguimiento Actor => new(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        "Estudiante", User.Identity?.Name ?? "Estudiante");

    public async Task OnGetAsync()
    {
        Ficha = await _service.PorUsuarioAsync(Actor.UsuarioId);
        if (Ficha != null) Seguimiento = await _seguimiento.VistaAsync(Ficha.PerfilEstudianteId, Actor);
        ViewData["AvisoSeguimiento"] = AvisoSeguimiento;
        ViewData["ErrorSeguimiento"] = ErrorSeguimiento;
    }

    /// <summary>El estudiante escribe a su nutricionista (y puede pedir consulta médica).</summary>
    public async Task<IActionResult> OnPostComentarAsync(string? texto, bool consultaMedica)
    {
        var ficha = await _service.PorUsuarioAsync(Actor.UsuarioId);
        if (ficha == null) return Forbid();
        var r = await _seguimiento.ComentarAsync(ficha.PerfilEstudianteId, Actor, texto, consultaMedica);
        if (r.Exito) AvisoSeguimiento = consultaMedica ? "Enviado. Tu nutricionista y el médico escolar recibieron tu pedido de consulta." : "Comentario enviado a tu nutricionista.";
        else ErrorSeguimiento = r.Mensaje;
        return Redirect("/Modules/03_Alimentos/MiNutricion#comentarios");
    }
}
