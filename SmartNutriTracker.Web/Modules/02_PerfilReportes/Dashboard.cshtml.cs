using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes;

/// <summary>HU-12: dashboard docente con el estado general de sus estudiantes para identificar riesgos.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Docente,Admin,Médico")]
public class DashboardModel : PageModel
{
    private readonly PerfilReportesService _servicio;

    public DashboardModel(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    public DashboardDto Datos { get; set; } = new();

    public async Task OnGetAsync()
    {
        Datos = await _servicio.ObtenerDashboardAsync(User.ObtenerRol(), User.ObtenerUsuarioId());
    }
}
