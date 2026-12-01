using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Controllers;

/// <summary>
/// Equipo 3 — HU-14 / HU-15: CRUD del catálogo de alimentos.
/// Acepta sesión por cookie (vistas Razor) o token JWT Bearer (Swagger / otros equipos).
/// Lectura: cualquier usuario autenticado. Escritura: Nutricionista o Admin.
/// </summary>
[ApiController]
[Route("api/alimentos")]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth)]
public class AlimentosController : ControllerBase
{
    private readonly IAlimentoService _service;

    public AlimentosController(IAlimentoService service)
    {
        _service = service;
    }

    private string? UsuarioActual => User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;

    /// <summary>Busca alimentos con filtros, orden y paginación.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<AlimentoReadDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<AlimentoReadDto>>> Buscar([FromQuery] AlimentoFiltroDto filtro) =>
        Ok(await _service.BuscarAsync(filtro));

    /// <summary>Lista completa (sin paginar) para selectores; útil también para los equipos 4 y 5.</summary>
    [HttpGet("todos")]
    public async Task<ActionResult<List<AlimentoReadDto>>> Todos() => Ok(await _service.ListarTodosAsync());

    /// <summary>Categorías, unidades y tipos de comida disponibles.</summary>
    [HttpGet("catalogos")]
    public IActionResult Catalogos_() => Ok(new
    {
        categorias = Catalogos.Categorias,
        unidades = Catalogos.Unidades,
        tiposComida = Catalogos.TiposComida
    });

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AlimentoReadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlimentoReadDto>> Obtener(int id)
    {
        var alimento = await _service.ObtenerAsync(id);
        return alimento is null ? NotFound(new { mensaje = "Alimento no encontrado." }) : Ok(alimento);
    }

    /// <summary>HU-14: registra un alimento con su valor nutricional por 100 g.</summary>
    [HttpPost]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    [ProducesResponseType(typeof(AlimentoReadDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Crear([FromBody] AlimentoCreateDto dto)
    {
        var r = await _service.CrearAsync(dto, UsuarioActual);
        return r.Exito ? CreatedAtAction(nameof(Obtener), new { id = r.Datos!.Id }, r.Datos) : Respuesta(r);
    }

    /// <summary>HU-15: actualiza un alimento.</summary>
    [HttpPut("{id:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    [ProducesResponseType(typeof(AlimentoReadDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Actualizar(int id, [FromBody] AlimentoCreateDto dto)
    {
        var r = await _service.ActualizarAsync(id, dto, UsuarioActual);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
    }

    /// <summary>HU-15: elimina un alimento (409 si está siendo usado en algún menú).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(int id)
    {
        var r = await _service.EliminarAsync(id, UsuarioActual);
        return r.Exito ? NoContent() : Respuesta(r);
    }

    /// <summary>Marca o desmarca un alimento como favorito.</summary>
    [HttpPatch("{id:int}/favorito")]
    [Authorize(AuthenticationSchemes = AlimentosModulo.EsquemasAuth, Roles = AlimentosModulo.RolesEscritura)]
    public async Task<IActionResult> Favorito(int id)
    {
        var r = await _service.AlternarFavoritoAsync(id);
        return r.Exito ? Ok(r.Datos) : Respuesta(r);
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
