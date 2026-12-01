using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Models;

/// <summary>
/// Alerta (HU-27) o recordatorio (HU-28) dentro del sistema. Una fila por destinatario,
/// así cada usuario marca como leídas las suyas.
/// </summary>
[Table("Notificaciones")]
[Index(nameof(UsuarioId), nameof(Leida))]
[Index(nameof(UsuarioId), nameof(Clave), IsUnique = true)]
public class Notificacion
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>Usuario que recibe la notificación.</summary>
    public int UsuarioId { get; set; }

    /// <summary>"Alerta" o "Recordatorio".</summary>
    [Required, StringLength(20)] public string Tipo { get; set; } = "Alerta";

    /// <summary>"Alta", "Media" o "Info".</summary>
    [Required, StringLength(10)] public string Severidad { get; set; } = "Info";

    [Required, StringLength(120)] public string Titulo { get; set; } = string.Empty;
    [Required, StringLength(600)] public string Mensaje { get; set; } = string.Empty;

    /// <summary>Página relacionada (ficha del estudiante, hábitos de hoy, etc.).</summary>
    [StringLength(200)] public string? Enlace { get; set; }

    /// <summary>Estudiante al que se refiere la alerta (si aplica).</summary>
    public int? PerfilEstudianteId { get; set; }

    /// <summary>Identifica la regla y el día: evita repetir la misma alerta al mismo usuario.</summary>
    [StringLength(120)] public string? Clave { get; set; }

    /// <summary>"Sistema", "Simulación" o el nombre de quien la envió.</summary>
    [Required, StringLength(120)] public string Origen { get; set; } = "Sistema";

    public bool Leida { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public DateTime? FechaLectura { get; set; }
}
