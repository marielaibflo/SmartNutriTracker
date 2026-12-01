using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Models;

/// <summary>HU-19: alimento que el estudiante consumió realmente en una comida del día.</summary>
[Table("ConsumosAlimentos")]
public class ConsumoAlimento
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int RegistroHabitoId { get; set; }

    [ForeignKey(nameof(RegistroHabitoId))]
    [DeleteBehavior(DeleteBehavior.Cascade)]
    public RegistroHabito? Registro { get; set; }

    public int AlimentoId { get; set; }

    [ForeignKey(nameof(AlimentoId))]
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Alimento? Alimento { get; set; }

    /// <summary>Desayuno, Almuerzo, Merienda, Cena o Snack.</summary>
    [Required, StringLength(20)] public string TipoComida { get; set; } = "Desayuno";

    /// <summary>Cantidad en la unidad indicada (g, ml o unid).</summary>
    [Range(0.1, 5000)] public double Cantidad { get; set; }
    [Required, StringLength(10)] public string Unidad { get; set; } = "g";
    public double Gramos { get; set; }

    /// <summary>true si se copió del menú que asignó el nutricionista.</summary>
    public bool DelMenuAsignado { get; set; }

    public DateTime FechaRegistro { get; set; } = DateTime.Now;
}
