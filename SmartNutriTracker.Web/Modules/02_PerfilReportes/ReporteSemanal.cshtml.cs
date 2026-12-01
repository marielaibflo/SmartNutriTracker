using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes;

/// <summary>HU-11: reporte nutricional semanal automático para seguimiento de cada estudiante.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Nutricionista,Docente,Admin,Médico")]
public class ReporteSemanalModel : PageModel
{
    private readonly PerfilReportesService _servicio;

    public ReporteSemanalModel(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    /// <summary>Cualquier fecha de la semana deseada; se normaliza al lunes. Vacío = semana actual.</summary>
    [BindProperty(SupportsGet = true)]
    public DateTime? Semana { get; set; }

    public ReporteSemanalDto Reporte { get; set; } = new();

    public async Task OnGetAsync()
    {
        Reporte = await _servicio.GenerarReporteSemanalAsync(Semana, User.ObtenerRol(), User.ObtenerUsuarioId());
    }

    public async Task<IActionResult> OnGetCsvAsync()
    {
        var reporte = await _servicio.GenerarReporteSemanalAsync(Semana, User.ObtenerRol(), User.ObtenerUsuarioId());
        var csv = PerfilReportesService.GenerarCsv(reporte);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();

        return File(bytes, "text/csv; charset=utf-8", $"reporte-nutricional-{reporte.Inicio:yyyy-MM-dd}.csv");
    }
}
