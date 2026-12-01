using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Estudiantes;

/// <summary>Ficha nutricional del estudiante para el nutricionista (diagnóstico, hábitos, menús, historial).</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class FichaModel : PageModel
{
    private readonly INutricionEstudianteService _nutricion;
    private readonly IEvaluacionService _evaluaciones;
    private readonly IActivacionCuentaService _activacion;
    private readonly ISeguimientoService _seguimiento;

    public FichaModel(INutricionEstudianteService nutricion, IEvaluacionService evaluaciones, IActivacionCuentaService activacion, ISeguimientoService seguimiento)
    {
        _nutricion = nutricion;
        _evaluaciones = evaluaciones;
        _activacion = activacion;
        _seguimiento = seguimiento;
    }

    public SeguimientoVistaDto Seguimiento { get; private set; } = new();
    [TempData] public string? AvisoSeguimiento { get; set; }
    [TempData] public string? ErrorSeguimiento { get; set; }

    private ActorSeguimiento Actor => new(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        User.FindFirstValue(ClaimTypes.Role) ?? "", User.Identity?.Name ?? "");

    public async Task<IActionResult> OnPostComentarAsync(int perfilId, string? texto)
    {
        var r = await _seguimiento.ComentarAsync(perfilId, Actor, texto, false);
        if (r.Exito) AvisoSeguimiento = "Respuesta enviada al estudiante."; else ErrorSeguimiento = r.Mensaje;
        return Redirect($"/Modules/03_Alimentos/Estudiantes/Ficha/{perfilId}#comentarios");
    }

    public async Task<IActionResult> OnPostDerivarAsync(int perfilId, string? motivo, string? prioridad)
    {
        var r = await _seguimiento.DerivarAsync(perfilId, Actor, motivo, prioridad ?? "Media");
        if (r.Exito) AvisoSeguimiento = r.Mensaje + " El médico recibió una alerta y el estudiante un aviso."; else ErrorSeguimiento = r.Mensaje;
        return Redirect($"/Modules/03_Alimentos/Estudiantes/Ficha/{perfilId}#comentarios");
    }

    /// <summary>Código recién generado (se muestra una sola vez; en la base solo queda su hash).</summary>
    public string? CodigoNuevo { get; private set; }
    public DateTime? CodigoExpira { get; private set; }
    public DateTime? CodigoVigenteHasta { get; private set; }
    public string? ErrorCodigo { get; private set; }

    public async Task<IActionResult> OnPostGenerarCodigoAsync(int perfilId)
    {
        if (!User.IsInRole("Admin")) return Forbid(); // solo el administrador da de alta cuentas
        var yo = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
        var (codigo, expira, error) = await _activacion.GenerarAsync(perfilId, yo);
        CodigoNuevo = codigo;
        CodigoExpira = expira;
        ErrorCodigo = error;
        return await OnGetAsync(perfilId);
    }

    public MiNutricionDto Ficha { get; private set; } = new();
    public PerfilEstudiante Perfil { get; private set; } = new();
    public int Edad { get; private set; }
    public EvaluacionResumenDto? Borrador { get; private set; }

    public async Task<IActionResult> OnGetAsync(int perfilId)
    {
        var perfil = await _evaluaciones.ObtenerPerfilAsync(perfilId);
        if (perfil is null) return NotFound();
        Perfil = perfil;
        Edad = CalculosNutricionales.CalcularEdad(perfil.FechaNacimiento);
        Ficha = (await _nutricion.PorFichaAsync(perfilId))!;
        Borrador = (await _evaluaciones.HistorialAsync(perfilId)).FirstOrDefault(h => h.Estado == "Borrador");
        Seguimiento = await _seguimiento.VistaAsync(perfilId, Actor);
        ViewData["AvisoSeguimiento"] = AvisoSeguimiento;
        ViewData["ErrorSeguimiento"] = ErrorSeguimiento;
        if (perfil.UsuarioId is null && CodigoNuevo is null)
            CodigoVigenteHasta = (await _activacion.VigenteAsync(perfilId))?.ExpiraUtc;
        return Page();
    }
}
