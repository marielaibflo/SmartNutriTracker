using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Models;

/// <summary>
/// Ficha del estudiante (HU-08). Guarda los datos personales y físicos actuales y el objetivo nutricional.
/// El historial de peso/talla vive en <see cref="MedicionAntropometrica"/>.
/// </summary>
[Table("PerfilesEstudiantes")]
[Index(nameof(UsuarioId), IsUnique = true)]
public class PerfilEstudiante
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>Cuenta de acceso (Usuarios.Id) vinculada, si el estudiante tiene login.</summary>
    public int? UsuarioId { get; set; }

    [Required]
    [StringLength(120)]
    public string NombreCompleto { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Documento { get; set; }

    [Required]
    [StringLength(40)]
    public string Curso { get; set; } = string.Empty;

    public DateTime FechaNacimiento { get; set; }

    [Required]
    [StringLength(15)]
    public string Sexo { get; set; } = string.Empty;

    public double PesoKg { get; set; }

    public double TallaCm { get; set; }

    [Required]
    [StringLength(60)]
    public string Objetivo { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Observaciones { get; set; }

    /// <summary>Usuarios.Id del docente que registró al estudiante.</summary>
    public int RegistradoPorId { get; set; }

    public DateTime FechaRegistro { get; set; } = DateTime.Now;

    public DateTime FechaActualizacion { get; set; } = DateTime.Now;

    public List<MedicionAntropometrica> Mediciones { get; set; } = new();

    [NotMapped]
    public double Imc => CalculosNutricionales.CalcularImc(PesoKg, TallaCm);

    [NotMapped]
    public string Clasificacion => CalculosNutricionales.Clasificar(Imc);

    [NotMapped]
    public int Edad => CalculosNutricionales.CalcularEdad(FechaNacimiento);
}
