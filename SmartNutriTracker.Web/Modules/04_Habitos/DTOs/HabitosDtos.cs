using System.ComponentModel.DataAnnotations;

namespace SmartNutriTracker.Web.Modules.Habitos.DTOs;

/// <summary>HU-20 / HU-22: datos de hábitos que se guardan para un día (todos opcionales).</summary>
public class HabitosDiaInputDto : IValidatableObject
{
    [Range(0, 16, ErrorMessage = "Las horas de sueño deben estar entre 0 y 16.")]
    public double? HorasSueno { get; set; }

    [Range(0, 30, ErrorMessage = "Los vasos de agua deben estar entre 0 y 30.")]
    public int? VasosAgua { get; set; }

    [Range(0, 600, ErrorMessage = "La actividad física debe estar entre 0 y 600 minutos.")]
    public int? MinutosActividad { get; set; }

    [StringLength(60)]
    public string? TipoActividad { get; set; }

    [Range(0, 15, ErrorMessage = "Las porciones de frutas y verduras deben estar entre 0 y 15.")]
    public int? PorcionesFrutasVerduras { get; set; }

    public bool? Desayuno { get; set; }

    [Range(0, 18, ErrorMessage = "Las horas de pantalla deben estar entre 0 y 18.")]
    public double? HorasPantalla { get; set; }

    [Range(0, 15, ErrorMessage = "Las bebidas azucaradas deben estar entre 0 y 15.")]
    public int? BebidasAzucaradas { get; set; }

    public bool? ComidaRapida { get; set; }

    [StringLength(300, ErrorMessage = "Las notas pueden tener hasta 300 caracteres.")]
    public string? Notas { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HorasSueno is double s && HorasPantalla is double p && s + p > 24)
            yield return new ValidationResult("Las horas de sueño y de pantalla juntas no pueden superar 24 horas.",
                new[] { nameof(HorasSueno), nameof(HorasPantalla) });
    }
}

/// <summary>HU-19: alimento consumido realmente.</summary>
public class ConsumoInputDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Elige un alimento.")]
    public int AlimentoId { get; set; }

    [Required(ErrorMessage = "Elige la comida.")]
    public string TipoComida { get; set; } = "Desayuno";

    [Range(0.1, 5000, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    public double Cantidad { get; set; }

    /// <summary>g, ml o unid. Si va vacío se usa la unidad de la porción del alimento.</summary>
    public string? Unidad { get; set; }
}

public class MetasInputDto
{
    [Range(4, 16, ErrorMessage = "El sueño mínimo debe estar entre 4 y 16 horas.")] public double HorasSuenoMin { get; set; }
    [Range(1, 20, ErrorMessage = "El agua mínima debe estar entre 1 y 20 vasos.")] public int VasosAguaMin { get; set; }
    [Range(10, 300, ErrorMessage = "La actividad mínima debe estar entre 10 y 300 minutos.")] public int MinutosActividadMin { get; set; }
    [Range(1, 12, ErrorMessage = "Las frutas y verduras deben estar entre 1 y 12 porciones.")] public int PorcionesFrutasVerdurasMin { get; set; }
    [Range(0, 12, ErrorMessage = "El máximo de pantalla debe estar entre 0 y 12 horas.")] public double HorasPantallaMax { get; set; }
    [Range(0, 10, ErrorMessage = "El máximo de bebidas azucaradas debe estar entre 0 y 10.")] public int BebidasAzucaradasMax { get; set; }
    [StringLength(300)] public string? Indicaciones { get; set; }
}

public class MetasDto : MetasInputDto
{
    public bool Personalizadas { get; set; }
    public string? AsignadoPor { get; set; }
    public DateTime? FechaActualizacion { get; set; }
}

/// <summary>Resultado de una meta en un día: cumplida, no cumplida o sin dato.</summary>
public record MetaDiaDto(string Clave, string Nombre, string Icono, string Valor, string Meta, bool? Cumplida);

public record ConsumoReadDto(int Id, int AlimentoId, string Alimento, string Icono, string TipoComida, double Cantidad,
    string Unidad, double Gramos, double Calorias, double Proteinas, double Carbohidratos, double Grasas, bool DelMenuAsignado);

public record TotalesComidaDto(string TipoComida, double Calorias, int Alimentos);

/// <summary>Todo lo de un día: hábitos, metas cumplidas, alimentos y totales.</summary>
public class DiaHabitosDto
{
    public int PerfilEstudianteId { get; set; }
    public string Estudiante { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public bool Existe { get; set; }
    public bool Editable { get; set; }
    public string? MotivoNoEditable { get; set; }
    public HabitosDiaInputDto Habitos { get; set; } = new();
    public string? RegistradoPor { get; set; }
    public DateTime? FechaActualizacion { get; set; }
    public MetasDto Metas { get; set; } = new();
    public List<MetaDiaDto> Cumplimiento { get; set; } = new();
    public int? Puntaje { get; set; }
    public List<ConsumoReadDto> Consumos { get; set; } = new();
    public List<TotalesComidaDto> PorComida { get; set; } = new();
    public double CaloriasConsumidas { get; set; }
    public double ProteinasConsumidas { get; set; }
    public double CarbohidratosConsumidos { get; set; }
    public double GrasasConsumidas { get; set; }
    /// <summary>Requerimiento diario de la última evaluación confirmada del nutricionista (si existe).</summary>
    public double? CaloriasObjetivo { get; set; }
    /// <summary>Comidas del menú asignado para ese día que se pueden copiar como "consumido".</summary>
    public List<string> MenusDisponibles { get; set; } = new();
}

/// <summary>HU-21: una fila del historial.</summary>
public class DiaHistorialDto
{
    public DateTime Fecha { get; set; }
    public bool Registrado { get; set; }
    public double? HorasSueno { get; set; }
    public int? VasosAgua { get; set; }
    public int? MinutosActividad { get; set; }
    public int? PorcionesFrutasVerduras { get; set; }
    public double? HorasPantalla { get; set; }
    public bool? Desayuno { get; set; }
    public double Calorias { get; set; }
    public int? Puntaje { get; set; }
    public int MetasCumplidas { get; set; }
    public int MetasEvaluadas { get; set; }
}

/// <summary>Comparación de la última semana con la anterior para un indicador.</summary>
public record TendenciaDto(string Indicador, string Icono, double? Actual, double? Anterior, string Unidad, string Estado, bool MasEsMejor);

public class HistorialHabitosDto
{
    public int PerfilEstudianteId { get; set; }
    public string Estudiante { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int Dias { get; set; }
    public List<DiaHistorialDto> Registros { get; set; } = new();
    public List<TendenciaDto> Tendencias { get; set; } = new();
    /// <summary>"Mejorando", "Estable", "Retroceso" o "Sin datos" según el puntaje promedio.</summary>
    public string TendenciaGeneral { get; set; } = "Sin datos";
    public double? PuntajePromedio { get; set; }
    public int DiasRegistrados { get; set; }
    public int RachaActual { get; set; }
    public MetasDto Metas { get; set; } = new();
}

/// <summary>Fila de la lista de estudiantes del nutricionista.</summary>
public class EstudianteHabitosDto
{
    public int PerfilEstudianteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int? UsuarioId { get; set; }
    public DateTime? UltimoRegistro { get; set; }
    public int DiasRegistrados7 { get; set; }
    public double? PuntajePromedio7 { get; set; }
    public string Tendencia { get; set; } = "Sin datos";
    public bool MetasPersonalizadas { get; set; }
}
