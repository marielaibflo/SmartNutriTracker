using System.ComponentModel.DataAnnotations;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.DTOs;

/// <summary>Formulario de evaluación que llena el nutricionista (medidas + cuestionario de hábitos + diagnóstico).</summary>
public class EvaluacionInputDto : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Selecciona un estudiante.")]
    public int PerfilEstudianteId { get; set; }

    public DateTime? Fecha { get; set; }

    [Required(ErrorMessage = "El peso es obligatorio.")]
    [Range(10, 250, ErrorMessage = "El peso debe estar entre 10 y 250 kg.")]
    public double? PesoKg { get; set; }

    [Required(ErrorMessage = "La talla es obligatoria.")]
    [Range(80, 230, ErrorMessage = "La talla debe estar entre 80 y 230 cm.")]
    public double? TallaCm { get; set; }

    [Range(30, 200, ErrorMessage = "La cintura debe estar entre 30 y 200 cm.")]
    public double? CinturaCm { get; set; }

    public string NivelActividad { get; set; } = "Ligero";

    [Range(1, 8, ErrorMessage = "Las comidas al día deben estar entre 1 y 8.")]
    public int ComidasPorDia { get; set; } = 4;

    public string FrecuenciaDesayuno { get; set; } = "Siempre";

    [Range(0, 15, ErrorMessage = "Valor entre 0 y 15.")] public int PorcionesFrutasDia { get; set; }
    [Range(0, 15, ErrorMessage = "Valor entre 0 y 15.")] public int PorcionesVerdurasDia { get; set; }
    [Range(0, 30, ErrorMessage = "Valor entre 0 y 30.")] public int VasosAguaDia { get; set; }
    [Range(0, 50, ErrorMessage = "Valor entre 0 y 50.")] public int BebidasAzucaradasSemana { get; set; }
    [Range(0, 30, ErrorMessage = "Valor entre 0 y 30.")] public int ComidaRapidaSemana { get; set; }
    [Range(0, 600, ErrorMessage = "Valor entre 0 y 600 minutos.")] public int MinutosActividadDia { get; set; }
    [Range(0, 16, ErrorMessage = "Valor entre 0 y 16 horas.")] public double HorasSuenoDia { get; set; } = 8;
    [Range(0, 18, ErrorMessage = "Valor entre 0 y 18 horas.")] public double HorasPantallaDia { get; set; }

    [StringLength(200)] public string? AlergiasRestricciones { get; set; }
    [StringLength(500)] public string? ObservacionesHabitos { get; set; }

    // Diagnóstico (si vienen vacíos se usan los sugeridos por el sistema)
    public string? ObjetivoNutricional { get; set; }

    [Range(800, 5000, ErrorMessage = "Las calorías objetivo deben estar entre 800 y 5000 kcal/día.")]
    public double? CaloriasObjetivo { get; set; }

    [StringLength(800, ErrorMessage = "El diagnóstico no puede superar 800 caracteres.")]
    public string? Diagnostico { get; set; }

    [StringLength(800, ErrorMessage = "Las indicaciones no pueden superar 800 caracteres.")]
    public string? Indicaciones { get; set; }

    /// <summary>true = confirmar diagnóstico (visible para el estudiante y adapta los menús); false = borrador.</summary>
    public bool Confirmar { get; set; }

    /// <summary>Registrar el peso y la talla también en la ficha del Equipo 2 (nueva medición en su historial).</summary>
    public bool ActualizarFicha { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!DiagnosticoNutricional.NivelesActividad.Contains(NivelActividad))
            yield return new ValidationResult("Selecciona un nivel de actividad válido.", new[] { nameof(NivelActividad) });
        if (!DiagnosticoNutricional.FrecuenciasDesayuno.Contains(FrecuenciaDesayuno))
            yield return new ValidationResult("Selecciona con qué frecuencia desayuna.", new[] { nameof(FrecuenciaDesayuno) });
        if (!string.IsNullOrWhiteSpace(ObjetivoNutricional) && !DiagnosticoNutricional.Objetivos.Contains(ObjetivoNutricional))
            yield return new ValidationResult("Selecciona un objetivo válido.", new[] { nameof(ObjetivoNutricional) });
        if (Fecha is { } f && f.Date > DateTime.Today)
            yield return new ValidationResult("La fecha de la evaluación no puede ser futura.", new[] { nameof(Fecha) });
        if (Confirmar && string.IsNullOrWhiteSpace(Diagnostico))
            yield return new ValidationResult("Escribe o revisa el diagnóstico antes de confirmarlo.", new[] { nameof(Diagnostico) });
    }
}

public class HabitoEvaluadoDto
{
    public string Habito { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
    /// <summary>Adecuado, Mejorable o Riesgo.</summary>
    public string Estado { get; set; } = "Adecuado";
    public string Recomendacion { get; set; } = string.Empty;
}

/// <summary>Lo que el sistema calcula y sugiere a partir del formulario (vista previa en tiempo real).</summary>
public class EvaluacionCalculoDto
{
    public double Imc { get; set; }
    public int EdadMeses { get; set; }
    public int EdadAnios => EdadMeses / 12;
    public double? ZScoreImc { get; set; }
    public string EstadoNutricional { get; set; } = string.Empty;
    public string Referencia { get; set; } = string.Empty;
    public List<HabitoEvaluadoDto> Habitos { get; set; } = new();
    public int PuntajeHabitos { get; set; }
    public double CaloriasSugeridas { get; set; }
    public string ObjetivoSugerido { get; set; } = string.Empty;
    public string DiagnosticoSugerido { get; set; } = string.Empty;
    public string IndicacionesSugeridas { get; set; } = string.Empty;
    /// <summary>Calorías por tiempo de comida según las calorías objetivo.</summary>
    public Dictionary<string, double> CaloriasPorComida { get; set; } = new();
}

public class EvaluacionReadDto
{
    public int Id { get; set; }
    public int PerfilEstudianteId { get; set; }
    public string EstudianteNombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string Sexo { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public double PesoKg { get; set; }
    public double TallaCm { get; set; }
    public double? CinturaCm { get; set; }
    public string NivelActividad { get; set; } = string.Empty;
    public int ComidasPorDia { get; set; }
    public string FrecuenciaDesayuno { get; set; } = string.Empty;
    public int PorcionesFrutasDia { get; set; }
    public int PorcionesVerdurasDia { get; set; }
    public int VasosAguaDia { get; set; }
    public int BebidasAzucaradasSemana { get; set; }
    public int ComidaRapidaSemana { get; set; }
    public int MinutosActividadDia { get; set; }
    public double HorasSuenoDia { get; set; }
    public double HorasPantallaDia { get; set; }
    public string? AlergiasRestricciones { get; set; }
    public string? ObservacionesHabitos { get; set; }
    public string ObjetivoNutricional { get; set; } = string.Empty;
    public double CaloriasObjetivo { get; set; }
    public string Diagnostico { get; set; } = string.Empty;
    public string? Indicaciones { get; set; }
    public string Estado { get; set; } = "Borrador";
    public DateTime FechaRegistro { get; set; }
    public DateTime? FechaConfirmacion { get; set; }
    public string? RegistradoPor { get; set; }
    /// <summary>Resultados (IMC, z, estado, hábitos, calorías por comida).</summary>
    public EvaluacionCalculoDto Calculo { get; set; } = new();
}

/// <summary>Fila de la lista de estudiantes que atiende el nutricionista.</summary>
public class EstudianteNutricionDto
{
    public int PerfilEstudianteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int Edad { get; set; }
    public string Sexo { get; set; } = string.Empty;
    public bool TieneCuenta { get; set; }
    /// <summary>Usuarios.Id del estudiante (para mostrar su foto de perfil).</summary>
    public int? UsuarioId { get; set; }
    public int? UltimaEvaluacionId { get; set; }
    public DateTime? FechaUltimaEvaluacion { get; set; }
    public string? EstadoEvaluacion { get; set; }
    public string? EstadoNutricional { get; set; }
    public double? ZScoreImc { get; set; }
    public int? PuntajeHabitos { get; set; }
    public double? CaloriasObjetivo { get; set; }
    public int MenusAsignados { get; set; }
}

/// <summary>Opción del selector de estudiantes del asistente de menús.</summary>
public class EstudianteOpcionDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string? EstadoNutricional { get; set; }
    public string? ObjetivoNutricional { get; set; }
    public double? CaloriasObjetivo { get; set; }
    public string? AlergiasRestricciones { get; set; }
}

/// <summary>Lo que ve el estudiante en "Mi nutrición" (solo lectura).</summary>
public class MiNutricionDto
{
    public int PerfilEstudianteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public EvaluacionReadDto? UltimaEvaluacion { get; set; }
    public List<EvaluacionResumenDto> Historial { get; set; } = new();
    public List<MenuCardDto> Menus { get; set; } = new();
}

public class EvaluacionResumenDto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public double PesoKg { get; set; }
    public double Imc { get; set; }
    public double? ZScoreImc { get; set; }
    public string EstadoNutricional { get; set; } = string.Empty;
    public int PuntajeHabitos { get; set; }
    public string Estado { get; set; } = string.Empty;
}
