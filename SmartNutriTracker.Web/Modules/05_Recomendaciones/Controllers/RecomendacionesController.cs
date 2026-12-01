using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Web.Modules.Recomendaciones.Controllers;

/// <summary>Módulo 05 – Recomendaciones inteligentes (Equipo 5). HU-23 a HU-26.</summary>
[ApiController]
[Route("api/recomendaciones")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class RecomendacionesController : ControllerBase
{
    private readonly IRecomendacionesService _servicio;

    public RecomendacionesController(IRecomendacionesService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>HU-26: calcula IMC, estado, calorías y macronutrientes con datos libres (no guarda nada).</summary>
    [HttpPost("calcular")]
    [ProducesResponseType(typeof(RequerimientoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult Calcular([FromBody] PerfilCalculoDto perfil) => Respuesta(_servicio.Calcular(perfil));

    /// <summary>HU-23 + HU-24: menú del día recomendado para datos libres (calculadora).</summary>
    [HttpPost("menu")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = RecomendacionesModulo.RolesSalud)]
    [ProducesResponseType(typeof(MenuRecomendadoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> MenuLibre([FromBody] PerfilCalculoDto perfil, [FromQuery] int opcion = 1) =>
        Respuesta(await _servicio.RecomendarLibreAsync(perfil, opcion));

    /// <summary>HU-23: mi menú recomendado (estudiante), según el diagnóstico y objetivo que asignó mi nutricionista.</summary>
    [HttpGet("mi-menu")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    [ProducesResponseType(typeof(MenuRecomendadoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> MiMenu([FromQuery] DateTime? fecha, [FromQuery] int opcion = 1)
    {
        var id = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        var perfil = await _servicio.PerfilDeUsuarioAsync(id);
        if (perfil == null) return NotFound(new { mensaje = "Tu cuenta no está vinculada a una ficha de estudiante." });
        return Respuesta(await _servicio.RecomendarEstudianteAsync(perfil.Value, fecha ?? DateTime.Today, opcion));
    }

    /// <summary>HU-23 / HU-24 / HU-25: menú recomendado para un estudiante (personal de salud).</summary>
    [HttpGet("estudiantes/{perfilId:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = RecomendacionesModulo.RolesSalud)]
    [ProducesResponseType(typeof(MenuRecomendadoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeEstudiante(int perfilId, [FromQuery] DateTime? fecha, [FromQuery] int opcion = 1) =>
        Respuesta(await _servicio.RecomendarEstudianteAsync(perfilId, fecha ?? DateTime.Today, opcion));

    /// <summary>Guarda la recomendación como menús asignados al estudiante para esa fecha (Módulo 03).</summary>
    [HttpPost("estudiantes/{perfilId:int}/asignar")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = RecomendacionesModulo.RolesSalud)]
    public async Task<IActionResult> Asignar(int perfilId, [FromQuery] DateTime? fecha, [FromQuery] int opcion = 1) =>
        Respuesta(await _servicio.AsignarAsync(perfilId, fecha ?? DateTime.Today, opcion, User.FindFirstValue(ClaimTypes.Email) ?? "Nutricionista"));

    private IActionResult Respuesta<T>(ResultadoServicio<T> r)
    {
        if (r.Exito) return Ok(r.Datos);
        if (r.Codigo == 400)
        {
            foreach (var (campo, mensajes) in r.Errores)
                foreach (var m in mensajes) ModelState.AddModelError(campo, m);
            return ValidationProblem(ModelState);
        }
        return StatusCode(r.Codigo, new { mensaje = r.Mensaje });
    }
}
