using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Controllers;

/// <summary>
/// Equipo 3 — HU-16 / HU-17: menús diarios y resumen nutricional.
/// </summary>
[ApiController]
[Route("api/menus")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class MenusController : ControllerBase
{
    private readonly IMenuService _service;

    public MenusController(IMenuService service)
    {
        _service = service;
    }

    private string? UsuarioActual => User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;

    /// <summary>Lista los menús como tarjetas (filtros: tipo de comida, texto, semáforo, estudiante).</summary>
    [HttpGet]
    public async Task<ActionResult<List<MenuCardDto>>> Listar(
        [FromQuery] string? tipoComida, [FromQuery] string? buscar, [FromQuery] string? semaforo, [FromQuery] int? estudianteId) =>
        Ok(await _service.ListarAsync(tipoComida, buscar, semaforo, estudianteId));

    /// <summary>Detalle del menú con sus alimentos y el resumen nutricional (HU-17).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MenuReadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuReadDto>> Obtener(int id)
    {
        var menu = await _service.ObtenerAsync(id);
        return menu is null ? NotFound(new { mensaje = "Menú no encontrado." }) : Ok(menu);
    }

    /// <summary>HU-17: valor total del menú y si es saludable (solo el resumen).</summary>
    [HttpGet("{id:int}/resumen")]
    public async Task<ActionResult<ResumenNutricionalDto>> Resumen(int id)
    {
        var menu = await _service.ObtenerAsync(id);
        return menu is null ? NotFound(new { mensaje = "Menú no encontrado." }) : Ok(menu.Resumen);
    }

    /// <summary>Calcula el resumen nutricional en tiempo real sin guardar (asistente pasos 3 y 4).</summary>
    [HttpPost("calcular")]
    public async Task<IActionResult> Calcular([FromBody] CalcularMenuDto dto)
    {
        var r = await _service.CalcularAsync(dto);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
    }

    /// <summary>HU-16: crea un menú diario asignando alimentos y cantidades.</summary>
    [HttpPost]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    [ProducesResponseType(typeof(MenuReadDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Crear([FromBody] MenuCreateDto dto)
    {
        var r = await _service.CrearAsync(dto, UsuarioActual);
        return r.Exito ? CreatedAtAction(nameof(Obtener), new { id = r.Datos!.Id }, r.Datos) : Respuesta(r);
    }

    [HttpPut("{id:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    public async Task<IActionResult> Actualizar(int id, [FromBody] MenuCreateDto dto)
    {
        var r = await _service.ActualizarAsync(id, dto, UsuarioActual);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
    }

    /// <summary>Crea una copia del menú con fecha de hoy.</summary>
    [HttpPost("{id:int}/clonar")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    public async Task<IActionResult> Clonar(int id)
    {
        var r = await _service.ClonarAsync(id, UsuarioActual);
        return r.Exito ? CreatedAtAction(nameof(Obtener), new { id = r.Datos!.Id }, r.Datos) : Respuesta(r);
    }

    [HttpDelete("{id:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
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
