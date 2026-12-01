using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Models;

/// <summary>
/// HU-20 / HU-22: registro diario de hábitos de un estudiante (un registro por día).
/// Lo llena el estudiante (autorreporte) y el nutricionista puede corregirlo.
/// Los campos son opcionales: solo se evalúan los que se llenaron.
/// </summary>
[Table("RegistrosHabitos")]
[Index(nameof(PerfilEstudianteId), nameof(Fecha), IsUnique = true)]
public class RegistroHabito
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    [DeleteBehavior(DeleteBehavior.Cascade)]
    public PerfilEstudiante? Estudiante { get; set; }

    /// <summary>Día del registro (solo fecha, sin hora).</summary>
    public DateTime Fecha { get; set; }

    [Range(0, 16)] public double? HorasSueno { get; set; }
    [Range(0, 30)] public int? VasosAgua { get; set; }
    [Range(0, 600)] public int? MinutosActividad { get; set; }
    [StringLength(60)] public string? TipoActividad { get; set; }
    [Range(0, 15)] public int? PorcionesFrutasVerduras { get; set; }
    public bool? Desayuno { get; set; }
    [Range(0, 18)] public double? HorasPantalla { get; set; }
    [Range(0, 15)] public int? BebidasAzucaradas { get; set; }
    public bool? ComidaRapida { get; set; }

    [StringLength(300)] public string? Notas { get; set; }

    /// <summary>Rol de quien registró o corrigió por última vez (Estudiante, Nutricionista, Médico, Admin).</summary>
    [StringLength(30)] public string RegistradoPor { get; set; } = "Estudiante";
    public int RegistradoPorUsuarioId { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public DateTime? FechaActualizacion { get; set; }

    public List<ConsumoAlimento> Consumos { get; set; } = new();
}
