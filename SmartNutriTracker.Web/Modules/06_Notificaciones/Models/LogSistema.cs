using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Models;

/// <summary>HU-29: registro global de errores, advertencias y llamadas a la API.</summary>
[Table("LogsSistema")]
[Index(nameof(Fecha))]
public class LogSistema
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    public DateTime Fecha { get; set; } = DateTime.Now;

    /// <summary>Information, Warning, Error o Critical.</summary>
    [Required, StringLength(15)] public string Nivel { get; set; } = "Information";

    [Required, StringLength(150)] public string Categoria { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Mensaje { get; set; } = string.Empty;

    [StringLength(10)] public string? Metodo { get; set; }
    [StringLength(300)] public string? Ruta { get; set; }
    public int? CodigoEstado { get; set; }
    public int? DuracionMs { get; set; }
    [StringLength(150)] public string? Usuario { get; set; }
    [StringLength(64)] public string? TraceId { get; set; }

    /// <summary>Tipo y mensaje de la excepción con las primeras líneas de la traza.</summary>
    [StringLength(4000)] public string? Excepcion { get; set; }
}
