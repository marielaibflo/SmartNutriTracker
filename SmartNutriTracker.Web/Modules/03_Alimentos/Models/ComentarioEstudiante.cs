using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// Conversación entre el estudiante y el personal de salud (nutricionista / médico) sobre su alimentación.
/// </summary>
[Table("ComentariosEstudiantes")]
[Index(nameof(PerfilEstudianteId), nameof(Fecha))]
public class ComentarioEstudiante
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int PerfilEstudianteId { get; set; }

    [ForeignKey(nameof(PerfilEstudianteId))]
    [DeleteBehavior(DeleteBehavior.Cascade)]
    public PerfilEstudiante? Estudiante { get; set; }

    public int AutorUsuarioId { get; set; }
    [Required, StringLength(120)] public string Autor { get; set; } = string.Empty;
    [Required, StringLength(30)] public string RolAutor { get; set; } = "Estudiante";

    [Required, StringLength(500, MinimumLength = 2)] public string Texto { get; set; } = string.Empty;

    /// <summary>"General", "Menú" o "Consulta médica".</summary>
    [Required, StringLength(30)] public string Tema { get; set; } = "General";

    public DateTime Fecha { get; set; } = DateTime.Now;
}
