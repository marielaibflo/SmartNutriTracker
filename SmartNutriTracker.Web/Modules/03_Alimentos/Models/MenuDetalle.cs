using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// Tabla intermedia (muchos a muchos con datos extra) entre MenuDiario y Alimento.
/// Guarda la cantidad elegida y los gramos equivalentes para calcular el resumen nutricional.
/// </summary>
[Table("MenuDetalles")]
[Index(nameof(MenuDiarioId), nameof(AlimentoId), IsUnique = true)]
public class MenuDetalle
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int MenuDiarioId { get; set; }

    [ForeignKey(nameof(MenuDiarioId))]
    public MenuDiario? MenuDiario { get; set; }

    public int AlimentoId { get; set; }

    /// <summary>Restrict: no se puede borrar un alimento que está siendo usado en un menú.</summary>
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [ForeignKey(nameof(AlimentoId))]
    public Alimento? Alimento { get; set; }

    [Range(0.1, 5000, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    public double Cantidad { get; set; }

    /// <summary>g, ml o unid.</summary>
    [Required]
    [StringLength(10)]
    public string Unidad { get; set; } = "g";

    /// <summary>Cantidad convertida a gramos (para unid = cantidad × peso por unidad).</summary>
    public double Gramos { get; set; }

    public int Orden { get; set; }
}
