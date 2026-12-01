using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes;

/// <summary>
/// HU-09: visualizar información personal, IMC y objetivos.
/// Sin id muestra el perfil del usuario autenticado; con id lo ven docente (sus estudiantes), nutricionista y admin.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class PerfilModel : PageModel
{
    private readonly PerfilReportesService _servicio;

    public PerfilModel(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    [TempData]
    public string? Mensaje { get; set; }

    public PerfilEstudiante? Perfil { get; set; }
    public List<MedicionAntropometrica> Historial { get; set; } = new();
    public bool PuedeEditar { get; set; }
    public bool EsPropio { get; set; }
    public string Rol { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        var usuarioId = User.ObtenerUsuarioId();
        Rol = User.ObtenerRol();

        if (id is null)
        {
            Perfil = await _servicio.ObtenerPerfilPorUsuarioAsync(usuarioId);
        }
        else
        {
            Perfil = await _servicio.ObtenerPerfilAsync(id.Value);
            if (Perfil == null) return NotFound();

            if (Rol == "Estudiante" && Perfil.UsuarioId != usuarioId) return Forbid();
            if (Rol == "Docente" && Perfil.RegistradoPorId != usuarioId) return Forbid();
        }

        if (Perfil != null)
        {
            EsPropio = Perfil.UsuarioId == usuarioId;
            PuedeEditar = Rol == "Admin" || Rol == "Docente" || (Rol == "Estudiante" && EsPropio);
            Historial = Perfil.Mediciones.OrderByDescending(m => m.FechaMedicion).Take(12).ToList();
        }

        return Page();
    }
}
