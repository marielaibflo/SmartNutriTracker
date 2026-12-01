using System.ComponentModel.DataAnnotations;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.DTOs;

/// <summary>Un alimento dentro del menú con su cantidad (lo que envía el asistente de 4 pasos).</summary>
public class MenuItemDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Alimento inválido.")]
    public int AlimentoId { get; set; }

    [Range(0.1, 5000, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    public double Cantidad { get; set; }

    public string Unidad { get; set; } = "g";
}

/// <summary>DTO de creación/edición de un menú diario (HU-16).</summary>
public class MenuCreateDto : IValidatableObject
{
    [Required(ErrorMessage = "El nombre del menú es obligatorio.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "La fecha es obligatoria.")]
    public DateTime? Fecha { get; set; }

    [Required(ErrorMessage = "Selecciona el tipo de comida.")]
    public string TipoComida { get; set; } = string.Empty;

    /// <summary>Id de la ficha del estudiante (PerfilesEstudiantes.Id, Equipo 2). Opcional.</summary>
    public int? PerfilEstudianteId { get; set; }

    [StringLength(300, ErrorMessage = "Las observaciones no pueden superar 300 caracteres.")]
    public string? Observaciones { get; set; }

    public List<MenuItemDto> Items { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Catalogos.NormalizarTipoComida(TipoComida) is null)
            yield return new ValidationResult("El tipo de comida debe ser Desayuno, Almuerzo, Merienda o Cena.", new[] { nameof(TipoComida) });

        if (Items.Count == 0)
            yield return new ValidationResult("Agrega al menos un alimento al menú.", new[] { nameof(Items) });

        if (Items.Count > 25)
            yield return new ValidationResult("Un menú no puede tener más de 25 alimentos.", new[] { nameof(Items) });

        if (Items.GroupBy(i => i.AlimentoId).Any(g => g.Count() > 1))
            yield return new ValidationResult("Hay alimentos repetidos en el menú.", new[] { nameof(Items) });

        if (Items.Any(i => Catalogos.NormalizarUnidad(i.Unidad) is null))
            yield return new ValidationResult("La unidad de cada alimento debe ser g, ml o unid.", new[] { nameof(Items) });

        if (Fecha is { } f && (f.Date < DateTime.Today.AddYears(-1) || f.Date > DateTime.Today.AddYears(1)))
            yield return new ValidationResult("La fecha debe estar dentro de un año respecto a hoy.", new[] { nameof(Fecha) });
    }
}

/// <summary>Petición para calcular el resumen en tiempo real sin guardar (pasos 3 y 4 del asistente).</summary>
public class CalcularMenuDto
{
    public string TipoComida { get; set; } = "Desayuno";
    /// <summary>Si se indica, el resumen usa los rangos personalizados de su última evaluación confirmada.</summary>
    public int? PerfilEstudianteId { get; set; }
    public List<MenuItemDto> Items { get; set; } = new();
}

public class MenuItemReadDto
{
    public int AlimentoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Icono { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public double Cantidad { get; set; }
    public string Unidad { get; set; } = "g";
    public double Gramos { get; set; }
    public double Calorias { get; set; }
    public double Proteinas { get; set; }
    public double Carbohidratos { get; set; }
    public double Grasas { get; set; }
    /// <summary>Adecuado, Porción baja o Porción alta (comparado con la porción sugerida).</summary>
    public string EstadoPorcion { get; set; } = "Adecuado";
}

public class MenuReadDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string TipoComida { get; set; } = string.Empty;
    public int? PerfilEstudianteId { get; set; }
    public string? EstudianteNombre { get; set; }
    public string? Observaciones { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public string? CreadoPor { get; set; }
    public List<MenuItemReadDto> Items { get; set; } = new();
    public ResumenNutricionalDto Resumen { get; set; } = new();
}

/// <summary>Tarjeta de la lista de menús (mockup "Estados y variantes de la tarjeta").</summary>
public class MenuCardDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string TipoComida { get; set; } = string.Empty;
    public string? EstudianteNombre { get; set; }
    public string AlimentosTexto { get; set; } = string.Empty;
    public int CantidadAlimentos { get; set; }
    public double TotalCalorias { get; set; }
    public string Semaforo { get; set; } = "Verde";
    /// <summary>Estandar, Nuevo o UsadoSemana.</summary>
    public string Estado { get; set; } = "Estandar";
}

public class NutrienteResumenDto
{
    public string Nombre { get; set; } = string.Empty;
    public string Unidad { get; set; } = "g";
    public double Valor { get; set; }
    public double Minimo { get; set; }
    public double Maximo { get; set; }
    /// <summary>Valor respecto al máximo recomendado (0–100+).</summary>
    public int Porcentaje { get; set; }
    /// <summary>Bajo, Optimo o Alto.</summary>
    public string Estado { get; set; } = "Optimo";
    /// <summary>Texto para la vista: Excelente, Óptimo, Aceptable, Bajo, Alto.</summary>
    public string Etiqueta { get; set; } = string.Empty;
}

public class RecomendacionDto
{
    /// <summary>info, alerta o exito.</summary>
    public string Tipo { get; set; } = "info";
    public string Texto { get; set; } = string.Empty;
}

/// <summary>HU-17: valor total del menú y verificación de si es saludable.</summary>
public class ResumenNutricionalDto
{
    public string TipoComida { get; set; } = string.Empty;
    public double TotalGramos { get; set; }
    public NutrienteResumenDto Calorias { get; set; } = new();
    public NutrienteResumenDto Proteinas { get; set; } = new();
    public NutrienteResumenDto Carbohidratos { get; set; } = new();
    public NutrienteResumenDto Grasas { get; set; } = new();
    /// <summary>Verde, Amarillo o Rojo.</summary>
    public string Semaforo { get; set; } = "Verde";
    public string SemaforoTitulo { get; set; } = string.Empty;
    public string SemaforoDescripcion { get; set; } = string.Empty;
    public bool EsSaludable => Semaforo == "Verde";
    public List<RecomendacionDto> Recomendaciones { get; set; } = new();
    public List<MenuItemReadDto> Items { get; set; } = new();
    /// <summary>true si los rangos salen del diagnóstico del estudiante.</summary>
    public bool RangosPersonalizados { get; set; }
    public string RangosOrigen { get; set; } = string.Empty;
}
