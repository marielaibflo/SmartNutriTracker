using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// HU-16: Menú diario armado por el nutricionista (desayuno, almuerzo, merienda o cena).
/// </summary>
[Table("MenusDiarios")]
[Index(nameof(Fecha))]
public class MenuDiario
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre del menú es obligatorio.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime Fecha { get; set; } = DateTime.Today;

    /// <summary>Desayuno, Almuerzo, Merienda o Cena.</summary>
    [Required]
    [StringLength(20)]
    public string TipoComida { get; set; } = "Desayuno";

    /// <summary>
    /// Estudiante al que se asigna el menú (opcional). Usa la ficha del Equipo 2 (PerfilesEstudiantes),
    /// así se pueden asignar menús también a estudiantes que aún no tienen cuenta de acceso.
    /// </summary>
    public int? PerfilEstudianteId { get; set; }

    [DeleteBehavior(DeleteBehavior.SetNull)]
    [ForeignKey(nameof(PerfilEstudianteId))]
    public PerfilEstudiante? Estudiante { get; set; }

    [StringLength(300)]
    public string? Observaciones { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.Now;

    public DateTime? FechaModificacion { get; set; }

    [StringLength(150)]
    public string? CreadoPor { get; set; }

    /// <summary>Relación uno a muchos: un menú tiene muchos detalles (alimentos con su cantidad).</summary>
    public ICollection<MenuDetalle> Detalles { get; set; } = new List<MenuDetalle>();
}
