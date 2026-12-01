using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;

/// <summary>Datos para registrar un estudiante (HU-08). Lo usan el formulario Razor y POST /api/perfil-reportes/estudiantes.</summary>
public class RegistroEstudianteInput
{
    [Required(ErrorMessage = "El nombre completo es obligatorio.")]
    [StringLength(120, ErrorMessage = "Máximo 120 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Máximo 30 caracteres.")]
    public string? Documento { get; set; }

    [Required(ErrorMessage = "El curso es obligatorio (ej. 5to B).")]
    [StringLength(40, ErrorMessage = "Máximo 40 caracteres.")]
    public string Curso { get; set; } = string.Empty;

    [Required(ErrorMessage = "La fecha de nacimiento es obligatoria.")]
    public DateTime? FechaNacimiento { get; set; }

    [Required(ErrorMessage = "Selecciona el sexo.")]
    public string Sexo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El peso es obligatorio.")]
    [Range(10.0, 200.0, ErrorMessage = "El peso debe estar entre 10 y 200 kg.")]
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? PesoKg { get; set; }

    [Required(ErrorMessage = "La talla es obligatoria.")]
    [Range(80.0, 230.0, ErrorMessage = "La talla debe estar entre 80 y 230 cm.")]
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? TallaCm { get; set; }

    [Required(ErrorMessage = "Selecciona un objetivo nutricional.")]
    public string Objetivo { get; set; } = string.Empty;

    [StringLength(250, ErrorMessage = "Máximo 250 caracteres.")]
    public string? Observaciones { get; set; }

    /// <summary>Opcional. Si se envía, el estudiante podrá iniciar sesión y ver su perfil (HU-09).</summary>
    [EmailAddress(ErrorMessage = "Formato de correo inválido.")]
    [StringLength(150)]
    public string? Email { get; set; }

    /// <summary>Contraseña temporal; obligatoria solo si el correo aún no tiene cuenta.</summary>
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña temporal debe tener al menos 8 caracteres.")]
    public string? PasswordTemporal { get; set; }
}

/// <summary>
/// Datos para editar un perfil (HU-10). El estudiante solo cambia peso, talla y objetivo;
/// docente/admin también pueden cambiar los datos personales.
/// </summary>
public class EditarPerfilInput
{
    [StringLength(120)]
    public string? NombreCompleto { get; set; }

    [StringLength(30)]
    public string? Documento { get; set; }

    [StringLength(40)]
    public string? Curso { get; set; }

    public DateTime? FechaNacimiento { get; set; }

    public string? Sexo { get; set; }

    [Required(ErrorMessage = "El peso es obligatorio.")]
    [Range(10.0, 200.0, ErrorMessage = "El peso debe estar entre 10 y 200 kg.")]
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? PesoKg { get; set; }

    [Required(ErrorMessage = "La talla es obligatoria.")]
    [Range(80.0, 230.0, ErrorMessage = "La talla debe estar entre 80 y 230 cm.")]
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? TallaCm { get; set; }

    [Required(ErrorMessage = "Selecciona un objetivo nutricional.")]
    public string Objetivo { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Observaciones { get; set; }
}
