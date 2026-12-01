using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Controllers;

/// <summary>
/// Evaluación nutricional del estudiante: la registra y confirma SOLO el Nutricionista (o Admin).
/// Medidas + cuestionario de hábitos + diagnóstico IMC para la edad (OMS) + requerimiento diario.
/// </summary>
[ApiController]
[Route("api/evaluaciones")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
public class EvaluacionesController : ControllerBase
{
    private readonly IEvaluacionService _service;

    public EvaluacionesController(IEvaluacionService service)
    {
        _service = service;
    }

    private string? UsuarioActual => User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;
    private int UsuarioId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    /// <summary>Estudiantes (fichas del Equipo 2) con su última evaluación.</summary>
    [HttpGet("estudiantes")]
    public async Task<ActionResult<List<EstudianteNutricionDto>>> Estudiantes([FromQuery] string? buscar) =>
        Ok(await _service.ListarEstudiantesAsync(buscar));

    /// <summary>Historial de evaluaciones de un estudiante.</summary>
    [HttpGet("estudiante/{perfilId:int}")]
    public async Task<ActionResult<List<EvaluacionResumenDto>>> Historial(int perfilId) =>
        Ok(await _service.HistorialAsync(perfilId));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(EvaluacionReadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EvaluacionReadDto>> Obtener(int id)
    {
        var e = await _service.ObtenerAsync(id);
        return e is null ? NotFound(new { mensaje = "Evaluación no encontrada." }) : Ok(e);
    }

    /// <summary>Vista previa: IMC, z-score OMS, estado, hábitos, calorías y diagnóstico sugerido (no guarda).</summary>
    [HttpPost("calcular")]
    public async Task<IActionResult> Calcular([FromBody] EvaluacionInputDto dto)
    {
        var r = await _service.CalcularAsync(dto);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
    }

    /// <summary>Registra una evaluación (Confirmar = true la deja visible al estudiante y adapta sus menús).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EvaluacionReadDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Crear([FromBody] EvaluacionInputDto dto)
    {
        var r = await _service.CrearAsync(dto, UsuarioActual, UsuarioId);
        return r.Exito ? CreatedAtAction(nameof(Obtener), new { id = r.Datos!.Id }, r.Datos) : Respuesta(r);
    }

    /// <summary>Edita un borrador (o lo confirma). Las confirmadas no se modifican.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] EvaluacionInputDto dto)
    {
        var r = await _service.ActualizarAsync(id, dto, UsuarioActual, UsuarioId);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
    }

    /// <summary>Elimina un borrador.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var r = await _service.EliminarAsync(id, UsuarioActual);
        return r.Exito ? NoContent() : Respuesta(r);
    }

    private IActionResult Respuesta<T>(ResultadoServicio<T> r)
    {
        if (r.Codigo == 400)
        {
            foreach (var (campo, mensajes) in r.Errores)
                foreach (var m in mensajes) ModelState.AddModelError(campo, m);
            return ValidationProblem(ModelState);
        }
        return StatusCode(r.Codigo, new { mensaje = r.Mensaje });
    }
}

/// <summary>
/// Consulta de solo lectura de la nutrición del estudiante (diagnóstico, hábitos y menús asignados).
/// El estudiante solo ve lo suyo (se toma de su sesión); nutricionista, docente y admin pueden consultar cualquier ficha.
/// Pensado también para que el Equipo 2 lo muestre en el perfil del estudiante.
/// </summary>
[ApiController]
[Route("api/nutricion")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class NutricionController : ControllerBase
{
    private readonly INutricionEstudianteService _service;

    public NutricionController(INutricionEstudianteService service)
    {
        _service = service;
    }

    /// <summary>Estudiante: mi diagnóstico, mis hábitos y mis menús.</summary>
    [HttpGet("mi-resumen")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    public async Task<ActionResult<MiNutricionDto>> MiResumen()
    {
        var usuarioId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
        var r = await _service.PorUsuarioAsync(usuarioId);
        return r is null ? NotFound(new { mensaje = "Tu cuenta aún no está vinculada a una ficha de estudiante." }) : Ok(r);
    }

    /// <summary>Nutrición de un estudiante por su ficha (PerfilesEstudiantes.Id).</summary>
    [HttpGet("estudiantes/{perfilId:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Nutricionista,Médico,Docente,Admin")]
    public async Task<ActionResult<MiNutricionDto>> DeEstudiante(int perfilId)
    {
        var r = await _service.PorFichaAsync(perfilId);
        return r is null ? NotFound(new { mensaje = "Estudiante no encontrado." }) : Ok(r);
    }
}
