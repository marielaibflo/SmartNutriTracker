using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Models;

/// <summary>
/// Código de un solo uso que el colegio entrega al estudiante para que active su cuenta
/// (se registra con su CI + este código; así nadie puede crearse una cuenta de estudiante por su cuenta).
/// Solo se guarda el hash SHA-256 del código.
/// </summary>
[Table("CodigosActivacion")]
[Index(nameof(PerfilEstudianteId))]
public class CodigoActivacion
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>Ficha del estudiante (PerfilesEstudiantes.Id, Equipo 2).</summary>
    public int PerfilEstudianteId { get; set; }

    [Required]
    [StringLength(64)]
    public string CodigoHash { get; set; } = string.Empty;

    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiraUtc { get; set; }

    public DateTime? UsadoUtc { get; set; }

    public int IntentosFallidos { get; set; }

    /// <summary>Usuarios.Id de quien generó el código.</summary>
    public int GeneradoPorId { get; set; }
}
