using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Menus;

/// <summary>HU-16: lista de menús diarios en tarjetas con filtros por tipo, texto y semáforo.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class IndexModel : PageModel
{
    private readonly IMenuService _service;

    public IndexModel(IMenuService service)
    {
        _service = service;
    }

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public string? Tipo { get; set; }
    [BindProperty(SupportsGet = true)] public string? Semaforo { get; set; }

    public List<MenuCardDto> Menus { get; private set; } = new();
    public int TotalVerde { get; private set; }
    public int TotalAmarillo { get; private set; }
    public int TotalRojo { get; private set; }
    public int TotalGeneral { get; private set; }
    public IReadOnlyList<string> Tipos => Catalogos.TiposComida;

    public async Task OnGetAsync()
    {
        Tipo = Catalogos.NormalizarTipoComida(Tipo);
        if (Semaforo is not ("Verde" or "Amarillo" or "Rojo")) Semaforo = null;

        Menus = await _service.ListarAsync(Tipo, Buscar, Semaforo, null);

        var todos = await _service.ListarAsync(null, null, null, null);
        TotalGeneral = todos.Count;
        TotalVerde = todos.Count(m => m.Semaforo == "Verde");
        TotalAmarillo = todos.Count(m => m.Semaforo == "Amarillo");
        TotalRojo = todos.Count(m => m.Semaforo == "Rojo");
    }

    public string UrlCon(string? tipo = "__", string? semaforo = "__")
    {
        var q = new Dictionary<string, string?>
        {
            ["buscar"] = Buscar,
            ["tipo"] = tipo == "__" ? Tipo : tipo,
            ["semaforo"] = semaforo == "__" ? Semaforo : semaforo
        };
        var qs = string.Join("&", q.Where(kv => !string.IsNullOrEmpty(kv.Value)).Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value!)}"));
        return "/Modules/03_Alimentos/Menus" + (qs.Length > 0 ? "?" + qs : "");
    }

    public static string ColorSemaforo(string s) => s switch { "Verde" => "#22c55e", "Amarillo" => "#f59e0b", _ => "#ef4444" };

    public static string ClaseTipo(string tipo) => tipo switch
    {
        "Desayuno" => "bg-emerald-50 text-emerald-700",
        "Almuerzo" => "bg-amber-50 text-amber-700",
        "Merienda" => "bg-pink-50 text-pink-700",
        _ => "bg-indigo-50 text-indigo-700"
    };
}
