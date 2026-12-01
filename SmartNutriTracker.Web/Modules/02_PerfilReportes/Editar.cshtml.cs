using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes;

/// <summary>
/// HU-10: el estudiante actualiza sus datos físicos y objetivo. Docente/Admin también pueden corregir datos personales.
/// Cada cambio de peso/talla genera una nueva medición en el historial.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class EditarModel : PageModel
{
    private readonly PerfilReportesService _servicio;

    public EditarModel(AppDbContext context)
    {
        _servicio = new PerfilReportesService(context);
    }

    [BindProperty]
    public EditarPerfilInput Input { get; set; } = new();

    public PerfilEstudiante? Perfil { get; set; }
    public bool EditaDatosPersonales { get; set; }

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        var resultado = await CargarAsync(id);
        if (resultado != null) return resultado;

        Input = new EditarPerfilInput
        {
            NombreCompleto = Perfil!.NombreCompleto,
            Documento = Perfil.Documento,
            Curso = Perfil.Curso,
            FechaNacimiento = Perfil.FechaNacimiento,
            Sexo = Perfil.Sexo,
            PesoKg = Perfil.PesoKg,
            TallaCm = Perfil.TallaCm,
            Objetivo = Perfil.Objetivo,
            Observaciones = Perfil.Observaciones
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int? id)
    {
        var resultado = await CargarAsync(id);
        if (resultado != null) return resultado;

        if (!ModelState.IsValid) return Page();

        var (actualizado, error) = await _servicio.ActualizarPerfilAsync(
            Perfil!.Id, Input, EditaDatosPersonales, User.ObtenerUsuarioId());

        if (error != null || actualizado == null)
        {
            ModelState.AddModelError(string.Empty, error ?? "No se pudo actualizar el perfil.");
            return Page();
        }

        TempData["Mensaje"] = "Perfil actualizado correctamente.";
        return RedirectToPage("/Modules/02_PerfilReportes/Perfil", new { id = Perfil.Id });
    }

    /// <summary>Carga el perfil y valida permisos. Devuelve null si todo está bien.</summary>
    private async Task<IActionResult?> CargarAsync(int? id)
    {
        var usuarioId = User.ObtenerUsuarioId();
        var rol = User.ObtenerRol();

        Perfil = id is null
            ? await _servicio.ObtenerPerfilPorUsuarioAsync(usuarioId)
            : await _servicio.ObtenerPerfilAsync(id.Value);

        if (Perfil == null)
        {
            if (id is null) return RedirectToPage("/Modules/02_PerfilReportes/Perfil");
            return NotFound();
        }

        if (rol == "Estudiante")
        {
            if (Perfil.UsuarioId != usuarioId) return Forbid();
            EditaDatosPersonales = false;
        }
        else if (rol == "Docente" || rol == "Admin")
        {
            if (rol == "Docente" && Perfil.RegistradoPorId != usuarioId) return Forbid();
            EditaDatosPersonales = true;
        }
        else
        {
            return Forbid();
        }

        return null;
    }
}
