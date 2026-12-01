using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// HU-14 / HU-15: Alimento del catálogo con su información nutricional por cada 100 g (o 100 ml).
/// </summary>
[Table("Alimentos")]
[Index(nameof(Nombre), IsUnique = true)]
[Index(nameof(Categoria))]
public class Alimento
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre del alimento es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    [Display(Name = "Nombre del alimento")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "La categoría es obligatoria.")]
    [StringLength(40)]
    public string Categoria { get; set; } = string.Empty;

    /// <summary>Emoji que se muestra en el catálogo y en el armado de menús.</summary>
    [StringLength(16)]
    public string Icono { get; set; } = "🍽️";

    /// <summary>Kilocalorías por cada 100 g.</summary>
    [Range(0, 900, ErrorMessage = "Las calorías deben estar entre 0 y 900 kcal por 100 g.")]
    public double Calorias { get; set; }

    [Range(0, 100, ErrorMessage = "Las proteínas deben estar entre 0 y 100 g.")]
    public double Proteinas { get; set; }

    [Range(0, 100, ErrorMessage = "Los carbohidratos deben estar entre 0 y 100 g.")]
    public double Carbohidratos { get; set; }

    [Range(0, 100, ErrorMessage = "Las grasas deben estar entre 0 y 100 g.")]
    public double Grasas { get; set; }

    /// <summary>Porción sugerida (cantidad numérica) expresada en <see cref="UnidadPorcion"/>.</summary>
    [Range(0.1, 2000, ErrorMessage = "La porción sugerida debe ser mayor que 0.")]
    public double PorcionSugerida { get; set; } = 100;

    /// <summary>g, ml o unid.</summary>
    [Required]
    [StringLength(10)]
    public string UnidadPorcion { get; set; } = "g";

    /// <summary>Peso aproximado en gramos de una unidad (solo cuando la unidad es "unid"). Ej.: 1 manzana = 150 g.</summary>
    [Range(1, 2000, ErrorMessage = "El peso por unidad debe estar entre 1 y 2000 g.")]
    public double? PesoUnidadGramos { get; set; }

    public bool EsFavorito { get; set; }

    public DateTime FechaRegistro { get; set; } = DateTime.Now;

    public DateTime? FechaModificacion { get; set; }

    [StringLength(150)]
    public string? RegistradoPor { get; set; }

    /// <summary>Un alimento puede aparecer en muchos menús (relación muchos a muchos mediante MenuDetalle).</summary>
    public ICollection<MenuDetalle> MenuDetalles { get; set; } = new List<MenuDetalle>();
}
