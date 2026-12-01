using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Notificaciones.DTOs;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;

namespace SmartNutriTracker.Web.Modules.Notificaciones;

/// <summary>HU-29: visor de logs globales (solo Admin).</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Admin")]
public class LogsModel : PageModel
{
    private readonly INotificacionesService _servicio;
    public LogsModel(INotificacionesService servicio) => _servicio = servicio;

    [BindProperty(SupportsGet = true)] public FiltroLogsDto Filtro { get; set; } = new();
    public List<LogDto> Logs { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Filtro.Cantidad = Filtro.Cantidad is < 1 or > 1000 ? 200 : Filtro.Cantidad;
        Logs = await _servicio.LogsAsync(Filtro);
    }
}
