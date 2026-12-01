using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos;

/// <summary>
/// HU-14 / HU-15: Catálogo de Alimentos (rol Nutricionista).
/// La lista se arma en el servidor (búsqueda, chips, filtros avanzados y paginación por query string);
/// crear, editar, eliminar y favoritos se hacen contra la API REST /api/alimentos.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class IndexModel : PageModel
{
    private readonly IAlimentoService _service;

    public IndexModel(IAlimentoService service)
    {
        _service = service;
    }

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public string? Categoria { get; set; }
    [BindProperty(SupportsGet = true)] public bool Saludables { get; set; }
    [BindProperty(SupportsGet = true)] public bool Favoritos { get; set; }
    [BindProperty(SupportsGet = true)] public double? CalMin { get; set; }
    [BindProperty(SupportsGet = true)] public double? CalMax { get; set; }
    [BindProperty(SupportsGet = true)] public double? ProtMin { get; set; }
    [BindProperty(SupportsGet = true)] public string? Orden { get; set; }
    [BindProperty(SupportsGet = true, Name = "p")] public int Pagina { get; set; } = 1;

    public PagedResultDto<AlimentoReadDto> Resultado { get; private set; } = new();
    public int TotalRegistrados { get; private set; }
    public IReadOnlyList<string> Categorias => Catalogos.Categorias;
    public bool HayFiltrosAvanzados => CalMin.HasValue || CalMax.HasValue || ProtMin.HasValue || !string.IsNullOrEmpty(Orden);

    public async Task OnGetAsync()
    {
        Categoria = Catalogos.NormalizarCategoria(Categoria);

        Resultado = await _service.BuscarAsync(new AlimentoFiltroDto
        {
            Buscar = Buscar,
            Categoria = Categoria,
            Saludables = Saludables,
            Favoritos = Favoritos,
            CaloriasMin = CalMin,
            CaloriasMax = CalMax,
            ProteinasMin = ProtMin,
            Orden = Orden,
            Pagina = Pagina < 1 ? 1 : Pagina,
            TamanoPagina = 10
        });

        TotalRegistrados = (await _service.BuscarAsync(new AlimentoFiltroDto { TamanoPagina = 1 })).TotalCount;
    }

    /// <summary>Construye la URL actual cambiando solo algunos parámetros (chips y paginación).</summary>
    public string UrlCon(string? categoria = "__", bool? saludables = null, bool? favoritos = null, int? pagina = null, bool limpiarChips = false)
    {
        var q = new Dictionary<string, string?>
        {
            ["buscar"] = Buscar,
            ["categoria"] = limpiarChips ? null : categoria == "__" ? Categoria : categoria,
            ["saludables"] = limpiarChips ? null : (saludables ?? Saludables) ? "true" : null,
            ["favoritos"] = limpiarChips ? null : (favoritos ?? Favoritos) ? "true" : null,
            ["calMin"] = CalMin?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["calMax"] = CalMax?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["protMin"] = ProtMin?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["orden"] = Orden,
            ["p"] = pagina is > 1 ? pagina.ToString() : null
        };
        var partes = q.Where(kv => !string.IsNullOrEmpty(kv.Value))
                      .Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value!)}");
        var qs = string.Join("&", partes);
        return "/Modules/03_Alimentos" + (qs.Length > 0 ? "?" + qs : "");
    }

    public static string ClaseCategoria(string categoria) => categoria switch
    {
        "Carnes" => "bg-red-100 text-red-700",
        "Cereales" => "bg-yellow-100 text-yellow-800",
        "Frutas" => "bg-green-100 text-green-700",
        "Lácteos" => "bg-blue-100 text-blue-700",
        "Verduras" => "bg-emerald-100 text-emerald-700",
        "Legumbres" => "bg-orange-100 text-orange-700",
        "Grasas saludables" => "bg-lime-100 text-lime-800",
        "Bebidas" => "bg-cyan-100 text-cyan-700",
        _ => "bg-slate-100 text-slate-700"
    };

    /// <summary>Ancho de la barra de macronutriente (escala por 100 g).</summary>
    public static int Ancho(double valor, double escala) => (int)Math.Clamp(Math.Round(valor / escala * 100), valor > 0 ? 3 : 0, 100);
}
