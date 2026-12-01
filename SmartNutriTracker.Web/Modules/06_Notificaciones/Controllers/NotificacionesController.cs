using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos;
using SmartNutriTracker.Web.Modules.Notificaciones.DTOs;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Controllers;

/// <summary>Módulo 06 – Centro de alertas y recordatorios (HU-27, HU-28) y logs globales (HU-29).</summary>
[ApiController]
[Route("api/notificaciones")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class NotificacionesController : ControllerBase
{
    private readonly INotificacionesService _servicio;

    public NotificacionesController(INotificacionesService servicio)
    {
        _servicio = servicio;
    }

    private Usuario6 Yo => new(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        User.FindFirstValue(ClaimTypes.Role) ?? "", User.Identity?.Name ?? "");

    /// <summary>Mis notificaciones. tipo = Alerta | Recordatorio (opcional).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<NotificacionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] string? tipo, [FromQuery] bool soloNoLeidas = false, [FromQuery] int cantidad = 100) =>
        Ok(await _servicio.ListarAsync(Yo.Id, tipo, soloNoLeidas, cantidad));

    /// <summary>Contadores para la campana 🔔 (no leídas por tipo).</summary>
    [HttpGet("resumen")]
    [ProducesResponseType(typeof(ResumenNotificacionesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Resumen() => Ok(await _servicio.ResumenAsync(Yo.Id));

    /// <summary>Marca una notificación propia como leída.</summary>
    [HttpPost("{id:int}/leer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Leer(int id) =>
        await _servicio.MarcarLeidaAsync(id, Yo.Id) ? NoContent() : NotFound(new { mensaje = "La notificación no existe." });

    /// <summary>Marca todas mis notificaciones como leídas.</summary>
    [HttpPost("leer-todas")]
    public async Task<IActionResult> LeerTodas() => Ok(new { marcadas = await _servicio.MarcarTodasLeidasAsync(Yo.Id) });

    /// <summary>
    /// Crea (o simula) una notificación. destino = "yo" para simular; el personal puede usar
    /// "estudiantes" (todos) o el Id del perfil de un estudiante.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Crear([FromBody] NotificacionCrearDto dto)
    {
        var r = await _servicio.CrearAsync(dto, Yo);
        return r.Exito ? Ok(new { enviadas = r.Datos, mensaje = r.Mensaje }) : BadRequest(new { mensaje = r.Mensaje, errores = r.Errores });
    }

    /// <summary>HU-27/HU-28: revisa ahora los hábitos de todos los estudiantes y genera las alertas y recordatorios del día.</summary>
    [HttpPost("revisar")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = NotificacionesModulo.RolesPersonal)]
    public async Task<IActionResult> Revisar() => Ok(new { creadas = await _servicio.GenerarAsync(DateTime.Now) });

    /// <summary>HU-29: logs globales (solo Admin). nivel = Information | Warning | Error | Errores.</summary>
    [HttpGet("logs")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = "Admin")]
    [ProducesResponseType(typeof(List<LogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logs([FromQuery] FiltroLogsDto filtro) => Ok(await _servicio.LogsAsync(filtro));
}
