using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes;

/// <summary>HU-08: el docente registra estudiantes para generar su historial nutricional.</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Docente,Admin")]
public class RegistroModel : PageModel
{
    private readonly PerfilReportesService _servicio;

    public RegistroModel(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    [BindProperty]
    public RegistroEstudianteInput Input { get; set; } = new();

    [TempData]
    public string? Mensaje { get; set; }

    public List<EstudianteResumenDto> Estudiantes { get; set; } = new();

    public async Task OnGetAsync()
    {
        await CargarListaAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await CargarListaAsync();
            return Page();
        }

        var (perfil, error) = await _servicio.RegistrarEstudianteAsync(Input, User.ObtenerUsuarioId());
        if (error != null || perfil == null)
        {
            ModelState.AddModelError(string.Empty, error ?? "No se pudo registrar al estudiante.");
            await CargarListaAsync();
            return Page();
        }

        Mensaje = $"Estudiante {perfil.NombreCompleto} registrado. Su historial nutricional ya fue iniciado.";
        return RedirectToPage();
    }

    private async Task CargarListaAsync()
    {
        Estudiantes = await _servicio.ListarEstudiantesAsync(User.ObtenerRol(), User.ObtenerUsuarioId());
    }
}
