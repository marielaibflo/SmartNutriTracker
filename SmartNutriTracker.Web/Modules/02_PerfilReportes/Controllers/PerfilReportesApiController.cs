using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Controllers;

/// <summary>
/// API REST del Equipo 2 (Módulo 02: Perfil y Reportes). HU-08 a HU-12.
/// Requiere token JWT (obtenido en POST /api/auth/login).
/// </summary>
[ApiController]
[Route("api/perfil-reportes")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class PerfilReportesApiController : ControllerBase
{
    private readonly PerfilReportesService _servicio;

    public PerfilReportesApiController(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    /// <summary>HU-08: registra un estudiante y crea su primera medición. Rol: Docente o Admin.</summary>
    [HttpPost("estudiantes")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Docente,Admin")]
    [ProducesResponseType(typeof(PerfilEstudianteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegistrarEstudiante([FromBody] RegistroEstudianteInput input)
    {
        var (perfil, error) = await _servicio.RegistrarEstudianteAsync(input, User.ObtenerUsuarioId());
        if (error != null || perfil == null)
            return BadRequest(new { mensaje = error ?? "No se pudo registrar al estudiante." });

        var dto = PerfilEstudianteDto.Desde(perfil);
        return CreatedAtAction(nameof(ObtenerEstudiante), new { id = perfil.Id }, dto);
    }

    /// <summary>HU-09: perfil, IMC, objetivo e historial del estudiante autenticado.</summary>
    [HttpGet("mi-perfil")]
    [ProducesResponseType(typeof(PerfilEstudianteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MiPerfil()
    {
        var perfil = await _servicio.ObtenerPerfilPorUsuarioAsync(User.ObtenerUsuarioId());
        if (perfil == null)
            return NotFound(new { mensaje = "El usuario autenticado no tiene una ficha de estudiante registrada." });

        return Ok(PerfilEstudianteDto.Desde(perfil));
    }

    /// <summary>HU-09: perfil de un estudiante. Docente (solo los suyos), Nutricionista y Admin.</summary>
    [HttpGet("estudiantes/{id:int}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Docente,Nutricionista,Admin,Médico")]
    [ProducesResponseType(typeof(PerfilEstudianteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerEstudiante(int id)
    {
        var perfil = await _servicio.ObtenerPerfilAsync(id);
        if (perfil == null) return NotFound();

        if (User.ObtenerRol() == "Docente" && perfil.RegistradoPorId != User.ObtenerUsuarioId())
            return Forbid();

        return Ok(PerfilEstudianteDto.Desde(perfil));
    }

    /// <summary>HU-10: el estudiante actualiza peso, talla y objetivo. Genera una nueva medición si cambian peso/talla.</summary>
    [HttpPut("mi-perfil")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Estudiante")]
    [ProducesResponseType(typeof(PerfilEstudianteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EditarMiPerfil([FromBody] EditarPerfilInput input)
    {
        var usuarioId = User.ObtenerUsuarioId();
        var actual = await _servicio.ObtenerPerfilPorUsuarioAsync(usuarioId);
        if (actual == null)
            return NotFound(new { mensaje = "El usuario autenticado no tiene una ficha de estudiante registrada." });

        var (_, error) = await _servicio.ActualizarPerfilAsync(actual.Id, input, editaDatosPersonales: false, actualizadoPorId: usuarioId);
        if (error != null) return BadRequest(new { mensaje = error });

        var actualizado = await _servicio.ObtenerPerfilAsync(actual.Id);
        return Ok(PerfilEstudianteDto.Desde(actualizado!));
    }

    /// <summary>HU-11: reporte nutricional semanal. Parámetro 'semana' = cualquier fecha de la semana (por defecto la actual).</summary>
    [HttpGet("reporte-semanal")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Nutricionista,Docente,Admin,Médico")]
    [ProducesResponseType(typeof(ReporteSemanalDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReporteSemanal([FromQuery] DateTime? semana)
    {
        var reporte = await _servicio.GenerarReporteSemanalAsync(semana, User.ObtenerRol(), User.ObtenerUsuarioId());
        return Ok(reporte);
    }

    /// <summary>HU-12: dashboard con el estado general de los estudiantes. Rol: Docente o Admin.</summary>
    [HttpGet("dashboard")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Docente,Admin,Médico")]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Dashboard()
    {
        var dashboard = await _servicio.ObtenerDashboardAsync(User.ObtenerRol(), User.ObtenerUsuarioId());
        return Ok(dashboard);
    }
}
