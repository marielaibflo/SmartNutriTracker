using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Menus;

/// <summary>
/// HU-16: asistente de 4 pasos para crear un menú (Datos → Alimentos → Cantidades → Resumen).
/// También sirve para editar (?id=) y para clonar (?clonarDe=) un menú existente.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class CrearModel : PageModel
{
    private readonly IMenuService _menus;
    private readonly IAlimentoService _alimentos;
    private readonly IEvaluacionService _evaluaciones;

    public CrearModel(IMenuService menus, IAlimentoService alimentos, IEvaluacionService evaluaciones)
    {
        _menus = menus;
        _alimentos = alimentos;
        _evaluaciones = evaluaciones;
    }

    /// <summary>crear, editar o clonar</summary>
    public string Modo { get; private set; } = "crear";
    public List<AlimentoReadDto> Alimentos { get; private set; } = new();
    public List<EstudianteOpcionDto> Estudiantes { get; private set; } = new();
    public object MenuInicial { get; private set; } = new();
    public string? NombreOriginal { get; private set; }

    /// <param name="perfilId">Opcional: abre el asistente con el estudiante ya elegido (desde su ficha nutricional).</param>
    public async Task<IActionResult> OnGetAsync(int? id, int? clonarDe, int? perfilId)
    {
        Alimentos = await _alimentos.ListarTodosAsync();
        Estudiantes = await _evaluaciones.OpcionesEstudiantesAsync();

        var origenId = id ?? clonarDe;
        if (origenId is int idMenu)
        {
            var menu = await _menus.ObtenerAsync(idMenu);
            if (menu is null) return NotFound();

            Modo = id.HasValue ? "editar" : "clonar";
            NombreOriginal = menu.Nombre;
            MenuInicial = new
            {
                id = Modo == "editar" ? menu.Id : (int?)null,
                nombre = Modo == "editar" ? menu.Nombre : (menu.Nombre.EndsWith(" (copia)") ? menu.Nombre : $"{menu.Nombre} (copia)"),
                fecha = (Modo == "editar" ? menu.Fecha : DateTime.Today).ToString("yyyy-MM-dd"),
                tipoComida = menu.TipoComida,
                perfilEstudianteId = menu.PerfilEstudianteId,
                observaciones = menu.Observaciones,
                items = menu.Items.Select(i => new { alimentoId = i.AlimentoId, cantidad = i.Cantidad, unidad = i.Unidad })
            };
        }
        else
        {
            MenuInicial = new
            {
                id = (int?)null,
                nombre = "",
                fecha = DateTime.Today.ToString("yyyy-MM-dd"),
                tipoComida = "Desayuno",
                perfilEstudianteId = Estudiantes.Any(e => e.Id == perfilId) ? perfilId : null,
                observaciones = "",
                items = Array.Empty<object>()
            };
        }

        return Page();
    }

    public IReadOnlyList<string> Categorias => Catalogos.Categorias;
}
