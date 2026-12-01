using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>Derivación del estudiante al médico escolar ("consulta a tu médico").</summary>
[Table("DerivacionesMedicas")]
[Index(nameof(Estado))]
public class DerivacionMedica
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    [DeleteBehavior(DeleteBehavior.Cascade)]
    public PerfilEstudiante? Estudiante { get; set; }

    [Required, StringLength(500, MinimumLength = 5)] public string Motivo { get; set; } = string.Empty;

    /// <summary>"Alta" (prioridad) o "Media".</summary>
    [Required, StringLength(10)] public string Prioridad { get; set; } = "Media";

    /// <summary>"Pendiente" o "Atendida".</summary>
    [Required, StringLength(15)] public string Estado { get; set; } = "Pendiente";

    public int CreadoPorUsuarioId { get; set; }
    [Required, StringLength(120)] public string CreadoPor { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.Now;

    [StringLength(800)] public string? NotaMedico { get; set; }
    [StringLength(120)] public string? AtendidoPor { get; set; }
    public DateTime? FechaAtencion { get; set; }
}
