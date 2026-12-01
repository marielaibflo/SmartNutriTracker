using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Models;

/// <summary>
/// Medición de peso/talla con IMC calculado. Cada registro o edición de datos físicos
/// agrega una fila: es la base del historial nutricional (HU-08/HU-10) y de los reportes (HU-11/HU-12).
/// </summary>
[Table("MedicionesAntropometricas")]
[Index(nameof(PerfilEstudianteId), nameof(FechaMedicion))]
public class MedicionAntropometrica
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    public PerfilEstudiante? PerfilEstudiante { get; set; }

    public DateTime FechaMedicion { get; set; } = DateTime.Now;

    public double PesoKg { get; set; }

    public double TallaCm { get; set; }

    public double Imc { get; set; }

    [Required]
    [StringLength(30)]
    public string Clasificacion { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Nota { get; set; }

    public int? RegistradoPorId { get; set; }
}
