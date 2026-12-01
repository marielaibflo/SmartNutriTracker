using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Models;

/// <summary>
/// Metas diarias de hábitos que el nutricionista asigna a cada estudiante.
/// Si no hay metas guardadas se usan las recomendaciones por edad (HabitosCalculadora.MetasPorDefecto).
/// </summary>
[Table("MetasHabitos")]
public class MetaHabitos
{
    /// <summary>Mismo Id que la ficha del estudiante (1 juego de metas por estudiante).</summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    [DeleteBehavior(DeleteBehavior.Cascade)]
    public PerfilEstudiante? Estudiante { get; set; }

    [Range(4, 16)] public double HorasSuenoMin { get; set; } = 9;
    [Range(1, 20)] public int VasosAguaMin { get; set; } = 6;
    [Range(10, 300)] public int MinutosActividadMin { get; set; } = 60;
    [Range(1, 12)] public int PorcionesFrutasVerdurasMin { get; set; } = 5;
    [Range(0, 12)] public double HorasPantallaMax { get; set; } = 2;
    [Range(0, 10)] public int BebidasAzucaradasMax { get; set; } = 1;

    [StringLength(300)] public string? Indicaciones { get; set; }

    [StringLength(150)] public string? AsignadoPor { get; set; }
    public DateTime FechaActualizacion { get; set; } = DateTime.Now;
}
