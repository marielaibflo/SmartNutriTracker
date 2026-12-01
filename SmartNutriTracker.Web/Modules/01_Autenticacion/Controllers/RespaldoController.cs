using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Controllers;

/// <summary>Solo el Admin: descarga una copia completa de la base de datos como archivo SQLite (.db).</summary>
[ApiController]
[Route("api/admin/respaldo")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Admin")]
public class RespaldoController : ControllerBase
{
    private readonly RespaldoService _respaldo;
    private readonly ILoginSeguroService _auditoria;

    public RespaldoController(RespaldoService respaldo, ILoginSeguroService auditoria)
    {
        _respaldo = respaldo;
        _auditoria = auditoria;
    }

    /// <summary>GET /api/admin/respaldo → SmartNutriTracker_copia_FECHA.db</summary>
    [HttpGet]
    public async Task<IActionResult> Descargar(CancellationToken ct)
    {
        var ruta = await _respaldo.GenerarSqliteAsync(ct);
        var bytes = await System.IO.File.ReadAllBytesAsync(ruta, ct);
        try { System.IO.File.Delete(ruta); } catch { /* temporal */ }

        await _auditoria.RegistrarAuditoriaAsync(User.FindFirstValue(ClaimTypes.Email) ?? "Admin", "Admin",
            User.FindFirstValue("EquipoAsignado"), true, "Web Razor", "Descargó una copia completa de la base de datos");
        return File(bytes, "application/vnd.sqlite3", Path.GetFileName(ruta));
    }
}
