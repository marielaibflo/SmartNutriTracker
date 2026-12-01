using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Menus;

/// <summary>Plan semanal de menús: el personal lo arma (o lo completa con el motor) y el estudiante lo ve.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Estudiante," + AlimentosModulo.RolesEscritura)]
public class PlanSemanalModel : PageModel
{
    private readonly ISeguimientoService _seguimiento;
    private readonly AppDbContext _db;

    public PlanSemanalModel(ISeguimientoService seguimiento, AppDbContext db)
    {
        _seguimiento = seguimiento;
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public int? PerfilId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Semana { get; set; }
    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }

    public bool EsEstudiante => User.IsInRole("Estudiante");
    public DateTime Lunes => SeguimientoService.Lunes(Semana ?? DateTime.Today);
    public List<DiaPlanDto> Dias { get; private set; } = new();
    public List<(int Id, string Nombre)> Estudiantes { get; private set; } = new();
    public string NombreEstudiante { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        if (EsEstudiante)
        {
            var yo = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
            var propio = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == yo);
            if (propio == null) return Redirect("/Modules/03_Alimentos/MiNutricion");
            PerfilId = propio.Id;
            NombreEstudiante = propio.NombreCompleto;
        }
        else
        {
            Estudiantes = (await _db.PerfilesEstudiantes.AsNoTracking().OrderBy(p => p.NombreCompleto)
                .Select(p => new { p.Id, p.NombreCompleto }).ToListAsync()).Select(p => (p.Id, p.NombreCompleto)).ToList();
            PerfilId ??= Estudiantes.FirstOrDefault().Id;
            NombreEstudiante = Estudiantes.FirstOrDefault(e => e.Id == PerfilId).Nombre ?? "";
            if (string.IsNullOrEmpty(NombreEstudiante)) return Estudiantes.Count == 0 ? Page() : NotFound();
        }
        Dias = await _seguimiento.PlanSemanalAsync(PerfilId!.Value, Lunes);
        return Page();
    }

    public async Task<IActionResult> OnPostGenerarAsync()
    {
        if (EsEstudiante || PerfilId == null) return Forbid();
        var actor = new ActorSeguimiento(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0,
            User.FindFirstValue(ClaimTypes.Role) ?? "", User.Identity?.Name ?? "");
        var r = await _seguimiento.GenerarSemanaAsync(PerfilId.Value, Lunes, actor);
        if (r.Exito) Mensaje = r.Mensaje; else Error = r.Mensaje;
        return Redirect($"/Modules/03_Alimentos/Menus/PlanSemanal?perfilId={PerfilId}&semana={Lunes:yyyy-MM-dd}");
    }

    public string Url(DateTime lunes) => $"?{(EsEstudiante ? "" : $"perfilId={PerfilId}&")}semana={lunes:yyyy-MM-dd}";
}
