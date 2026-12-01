using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// Evaluación nutricional que registra el NUTRICIONISTA cuando atiende al estudiante:
/// medidas + cuestionario de hábitos + diagnóstico (IMC para la edad OMS) confirmado por el profesional.
/// El estudiante solo puede verla. Se enlaza a la ficha del Equipo 2 (PerfilesEstudiantes).
/// </summary>
[Table("EvaluacionesNutricionales")]
[Index(nameof(PerfilEstudianteId), nameof(Fecha))]
public class EvaluacionNutricional
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    public PerfilEstudiante? PerfilEstudiante { get; set; }

    public DateTime Fecha { get; set; } = DateTime.Today;

    // ---------------- Medidas ----------------
    public double PesoKg { get; set; }
    public double TallaCm { get; set; }
    public double? CinturaCm { get; set; }

    /// <summary>Sedentario, Ligero, Moderado o Intenso.</summary>
    [Required, StringLength(20)]
    public string NivelActividad { get; set; } = "Ligero";

    // ---------------- Cuestionario de hábitos (lo llena el nutricionista) ----------------
    public int ComidasPorDia { get; set; } = 4;

    /// <summary>Siempre, A veces o Nunca.</summary>
    [Required, StringLength(20)]
    public string FrecuenciaDesayuno { get; set; } = "Siempre";

    public int PorcionesFrutasDia { get; set; }
    public int PorcionesVerdurasDia { get; set; }
    public int VasosAguaDia { get; set; }
    public int BebidasAzucaradasSemana { get; set; }
    public int ComidaRapidaSemana { get; set; }
    public int MinutosActividadDia { get; set; }
    public double HorasSuenoDia { get; set; } = 8;
    public double HorasPantallaDia { get; set; }

    [StringLength(200)]
    public string? AlergiasRestricciones { get; set; }

    [StringLength(500)]
    public string? ObservacionesHabitos { get; set; }

    // ---------------- Resultados calculados ----------------
    public double Imc { get; set; }
    public int EdadMeses { get; set; }
    public double? ZScoreImc { get; set; }

    /// <summary>Delgadez severa, Delgadez, Normal, Sobrepeso u Obesidad (OMS 2007, 5-19 años).</summary>
    [Required, StringLength(30)]
    public string EstadoNutricional { get; set; } = string.Empty;

    /// <summary>0 a 100: qué tan saludables son los hábitos reportados.</summary>
    public int PuntajeHabitos { get; set; }

    // ---------------- Diagnóstico del nutricionista ----------------
    /// <summary>Recuperar peso, Mantener peso saludable o Controlar peso.</summary>
    [Required, StringLength(40)]
    public string ObjetivoNutricional { get; set; } = "Mantener peso saludable";

    /// <summary>Requerimiento diario estimado (kcal), ajustable por el nutricionista.</summary>
    public double CaloriasObjetivo { get; set; }

    [Required, StringLength(800)]
    public string Diagnostico { get; set; } = string.Empty;

    [StringLength(800)]
    public string? Indicaciones { get; set; }

    /// <summary>Borrador o Confirmado. Solo las confirmadas se muestran al estudiante y adaptan los menús.</summary>
    [Required, StringLength(20)]
    public string Estado { get; set; } = "Borrador";

    public DateTime FechaRegistro { get; set; } = DateTime.Now;
    public DateTime? FechaConfirmacion { get; set; }

    [StringLength(150)]
    public string? RegistradoPor { get; set; }
}
