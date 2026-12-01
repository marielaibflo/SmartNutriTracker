using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Web.Modules.Habitos.Controllers;

/// <summary>
/// Módulo 04 – Registro de Hábitos (Equipo 4). HU-19 a HU-22.
/// El estudiante trabaja con "mi-dia" / "mi-historial". El personal de salud usa las rutas con {perfilId}.
/// Fechas en formato yyyy-MM-dd.
/// </summary>
[ApiController]
[Route("api/habitos")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class HabitosController : ControllerBase
{
    private readonly IHabitosService _servicio;

    public HabitosController(IHabitosService servicio)
    {
        _servicio = servicio;
    }

    // ---------------------------------------------------------- Estudiante (su propio registro)

    /// <summary>HU-20: mi registro de un día (hábitos, metas, alimentos y totales).</summary>
    [HttpGet("mi-dia")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    [ProducesResponseType(typeof(DiaHabitosDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> MiDia([FromQuery] DateTime? fecha) =>
        await ConMiPerfil(id => _servicio.ObtenerDiaAsync(id, fecha ?? DateTime.Today, Yo()));

    /// <summary>HU-20 / HU-22: guarda (o corrige) mis hábitos de un día.</summary>
    [HttpPut("mi-dia/{fecha:datetime}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    [ProducesResponseType(typeof(DiaHabitosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GuardarMiDia(DateTime fecha, [FromBody] HabitosDiaInputDto input) =>
        await ConMiPerfil(id => _servicio.GuardarHabitosAsync(id, fecha, input, Yo()));

    /// <summary>HU-19: agrega un alimento que consumí realmente.</summary>
    [HttpPost("mi-dia/{fecha:datetime}/consumos")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    [ProducesResponseType(typeof(DiaHabitosDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AgregarMiConsumo(DateTime fecha, [FromBody] ConsumoInputDto input) =>
        await ConMiPerfil(id => _servicio.AgregarConsumoAsync(id, fecha, input, Yo()));

    /// <summary>HU-19: "comí lo del menú": copia el menú asignado de esa comida.</summary>
    [HttpPost("mi-dia/{fecha:datetime}/copiar-menu/{tipoComida}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    public async Task<IActionResult> CopiarMiMenu(DateTime fecha, string tipoComida) =>
        await ConMiPerfil(id => _servicio.CopiarMenuAsignadoAsync(id, fecha, tipoComida, Yo()));

    /// <summary>HU-22: quita un alimento registrado por error.</summary>
    [HttpDelete("mis-consumos/{consumoId:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    public async Task<IActionResult> EliminarMiConsumo(int consumoId) =>
        await ConMiPerfil(id => _servicio.EliminarConsumoAsync(id, consumoId, Yo()));

    /// <summary>HU-21: mi historial con tendencias (mejoras o retrocesos).</summary>
    [HttpGet("mi-historial")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Estudiante")]
    [ProducesResponseType(typeof(HistorialHabitosDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> MiHistorial([FromQuery] int dias = 30) =>
        await ConMiPerfil(id => _servicio.HistorialAsync(id, dias));

    // ---------------------------------------------------------- Personal de salud

    /// <summary>Lista de estudiantes con su constancia y tendencia de los últimos 7 días.</summary>
    [HttpGet("estudiantes")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = HabitosModulo.RolesSalud)]
    [ProducesResponseType(typeof(List<EstudianteHabitosDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Estudiantes([FromQuery] string? buscar) => Ok(await _servicio.ListarEstudiantesAsync(buscar));

    [HttpGet("estudiantes/{perfilId:int}/dia")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = HabitosModulo.RolesSalud)]
    public async Task<IActionResult> DiaEstudiante(int perfilId, [FromQuery] DateTime? fecha) =>
        Respuesta(await _servicio.ObtenerDiaAsync(perfilId, fecha ?? DateTime.Today, Yo()));

    /// <summary>El nutricionista corrige o registra hábitos en nombre del estudiante (cualquier fecha pasada).</summary>
    [HttpPut("estudiantes/{perfilId:int}/dia/{fecha:datetime}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = HabitosModulo.RolesSalud)]
    public async Task<IActionResult> GuardarDiaEstudiante(int perfilId, DateTime fecha, [FromBody] HabitosDiaInputDto input) =>
        Respuesta(await _servicio.GuardarHabitosAsync(perfilId, fecha, input, Yo()));

    [HttpGet("estudiantes/{perfilId:int}/historial")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = HabitosModulo.RolesSalud)]
    public async Task<IActionResult> HistorialEstudiante(int perfilId, [FromQuery] int dias = 30) =>
        Respuesta(await _servicio.HistorialAsync(perfilId, dias));

    /// <summary>Asigna las metas diarias del estudiante.</summary>
    [HttpPut("estudiantes/{perfilId:int}/metas")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = HabitosModulo.RolesSalud)]
    [ProducesResponseType(typeof(MetasDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GuardarMetas(int perfilId, [FromBody] MetasInputDto input) =>
        Respuesta(await _servicio.GuardarMetasAsync(perfilId, input, Yo()));

    // ---------------------------------------------------------- Ayudantes

    private Actor Yo() => new(
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        User.FindFirstValue(ClaimTypes.Role) ?? "",
        User.FindFirstValue(ClaimTypes.Name) ?? "");

    private async Task<IActionResult> ConMiPerfil<T>(Func<int, Task<ResultadoServicio<T>>> accion)
    {
        var perfil = await _servicio.PerfilDeUsuarioAsync(Yo().UsuarioId);
        if (perfil == null) return NotFound(new { mensaje = "Tu cuenta no está vinculada a una ficha de estudiante." });
        return Respuesta(await accion(perfil.Value));
    }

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
