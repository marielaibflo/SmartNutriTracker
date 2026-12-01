using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Notificaciones.DTOs;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;

namespace SmartNutriTracker.Web.Modules.Notificaciones;

/// <summary>Centro de Alertas y Recordatorios (HU-27, HU-28) para todos los roles.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class IndexModel : PageModel
{
    private readonly INotificacionesService _servicio;

    public IndexModel(INotificacionesService servicio)
    {
        _servicio = servicio;
    }

    [BindProperty(SupportsGet = true)] public string? Tipo { get; set; }
    [BindProperty(SupportsGet = true)] public bool SoloNoLeidas { get; set; }
    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }

    public List<NotificacionDto> Notificaciones { get; private set; } = new();
    public ResumenNotificacionesDto Resumen { get; private set; } = new();
    public List<DestinoDto> Destinos { get; private set; } = new();
    public NotificacionCrearDto Nueva { get; set; } = new();

    public Usuario6 Yo => new(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0,
        User.FindFirstValue(ClaimTypes.Role) ?? "", User.Identity?.Name ?? "");

    public async Task OnGetAsync()
    {
        if (Tipo is not ("Alerta" or "Recordatorio")) Tipo = null;
        Notificaciones = await _servicio.ListarAsync(Yo.Id, Tipo, SoloNoLeidas, 200);
        Resumen = await _servicio.ResumenAsync(Yo.Id);
        Destinos = await _servicio.DestinosAsync(Yo);
    }

    public async Task<IActionResult> OnPostLeerAsync(int id)
    {
        await _servicio.MarcarLeidaAsync(id, Yo.Id);
        return Volver();
    }

    public async Task<IActionResult> OnPostLeerTodasAsync()
    {
        var n = await _servicio.MarcarTodasLeidasAsync(Yo.Id);
        Mensaje = n == 0 ? "No tenías notificaciones sin leer." : $"{n} notificación(es) marcadas como leídas.";
        return Volver();
    }

    public async Task<IActionResult> OnPostCrearAsync([Bind(Prefix = "Nueva")] NotificacionCrearDto nueva)
    {
        var r = await _servicio.CrearAsync(nueva, Yo);
        if (r.Exito) Mensaje = r.Mensaje; else Error = r.Mensaje;
        return Volver();
    }

    public async Task<IActionResult> OnPostRevisarAsync()
    {
        if (!Yo.EsPersonal) return Forbid();
        var n = await _servicio.GenerarAsync(DateTime.Now);
        Mensaje = n == 0 ? "Revisión completa: no hay alertas ni recordatorios nuevos." : $"Revisión completa: {n} notificación(es) nuevas.";
        return Volver();
    }

    private IActionResult Volver() => Redirect("/Modules/06_Notificaciones" + (Tipo is "Alerta" or "Recordatorio" ? "?tipo=" + Tipo : ""));
}
