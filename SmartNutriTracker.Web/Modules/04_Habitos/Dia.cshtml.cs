using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Web.Modules.Habitos;

/// <summary>
/// HU-19 (qué comí), HU-20 (hábitos del día) y HU-22 (corregir). El estudiante ve y edita su día;
/// el personal de salud puede ver y corregir el día de cualquier estudiante (?perfilId=).
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Estudiante,Nutricionista,Médico,Admin")]
public class DiaModel : HabitosPageBase
{
    private readonly AppDbContext _db;

    public DiaModel(IHabitosService servicio, AppDbContext db) : base(servicio)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public int? PerfilId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Fecha { get; set; }

    // No son [BindProperty]: cada formulario se recibe en su propio handler, así la validación
    // del formulario de hábitos no se mezcla con la del formulario de alimentos.
    public HabitosDiaInputDto Habitos { get; set; } = new();
    public ConsumoInputDto Consumo { get; set; } = new();

    public DiaHabitosDto Dia { get; private set; } = new();
    public List<DiaHistorialDto> Semana { get; private set; } = new();
    public List<Alimento> Alimentos { get; private set; } = new();

    public DateTime FechaDia => (Fecha ?? DateTime.Today).Date;
    public string RutaBase => $"/Modules/04_Habitos/Dia?{(EsEstudiante ? "" : $"perfilId={PerfilId}&")}";

    public async Task<IActionResult> OnGetAsync()
    {
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return EsEstudiante ? Redirect("/Modules/03_Alimentos/MiNutricion") : NotFound();
        PerfilId = perfil;

        var r = await Servicio.ObtenerDiaAsync(perfil.Value, FechaDia, Yo());
        if (!r.Exito) return NotFound();
        Dia = r.Datos!;
        Habitos = Dia.Habitos;
        Consumo = new ConsumoInputDto { TipoComida = SugerirComida(), Cantidad = 1 };

        // Tira de 7 días alrededor de la fecha elegida (sin pasar de hoy).
        var finTira = FechaDia.AddDays(3) > DateTime.Today ? DateTime.Today : FechaDia.AddDays(3);
        var hist = await Servicio.HistorialAsync(perfil.Value, 7, finTira);
        Semana = hist.Datos?.Registros.OrderBy(x => x.Fecha).ToList() ?? new();
        Alimentos = await _db.Alimentos.AsNoTracking().OrderBy(a => a.Categoria).ThenBy(a => a.Nombre).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostHabitosAsync([Bind(Prefix = "Habitos")] HabitosDiaInputDto habitos)
    {
        Habitos = habitos;
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return Forbid();
        if (!ModelState.IsValid)
        {
            Error = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m)) ?? "Revisa los datos.";
            return Volver();
        }
        var r = await Servicio.GuardarHabitosAsync(perfil.Value, FechaDia, Habitos, Yo());
        if (r.Exito) Mensaje = $"Hábitos guardados. Puntaje del día: {r.Datos!.Puntaje?.ToString() ?? "—"}/100."; else Error = r.Mensaje;
        return Volver();
    }

    public async Task<IActionResult> OnPostConsumoAsync([Bind(Prefix = "Consumo")] ConsumoInputDto consumo)
    {
        Consumo = consumo;
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return Forbid();
        var r = await Servicio.AgregarConsumoAsync(perfil.Value, FechaDia, Consumo, Yo());
        if (r.Exito) Mensaje = "Alimento agregado."; else Error = r.Mensaje;
        return Volver("comidas");
    }

    public async Task<IActionResult> OnPostEliminarConsumoAsync(int consumoId)
    {
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return Forbid();
        var r = await Servicio.EliminarConsumoAsync(perfil.Value, consumoId, Yo());
        if (r.Exito) Mensaje = "Alimento quitado."; else Error = r.Mensaje;
        return Volver("comidas");
    }

    public async Task<IActionResult> OnPostCopiarMenuAsync(string tipoComida)
    {
        var perfil = await ResolverPerfilAsync(PerfilId);
        if (perfil == null) return Forbid();
        var r = await Servicio.CopiarMenuAsignadoAsync(perfil.Value, FechaDia, tipoComida, Yo());
        if (r.Exito) Mensaje = $"Se registró tu {tipoComida.ToLowerInvariant()} del menú asignado."; else Error = r.Mensaje;
        return Volver("comidas");
    }

    private IActionResult Volver(string? ancla = null) =>
        Redirect($"{RutaBase}fecha={FechaDia:yyyy-MM-dd}{(ancla == null ? "" : "#" + ancla)}");

    private static string SugerirComida() => DateTime.Now.Hour switch
    {
        < 10 => "Desayuno",
        < 15 => "Almuerzo",
        < 18 => "Merienda",
        _ => "Cena"
    };

    public static string Kcal(double v) => v.ToString("0");
    public static string UnidadTexto(string u) => u == "unid" ? "unid." : u;
    public static string PorcionTexto(Alimento a) => $"{a.PorcionSugerida:0.#} {UnidadTexto(a.UnidadPorcion)}";
    public static double PorcionGramos(Alimento a) => NutricionCalculadora.PorcionEnGramos(a);
}
