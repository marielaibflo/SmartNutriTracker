using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Models;

/// <summary>
/// Catálogo de roles del sistema (Módulo 01). Los 4 roles base (Admin, Docente,
/// Nutricionista, Estudiante) se siembran automáticamente; los demás (ej. Médico)
/// se crean desde el botón "Nuevo rol" de la página de login.
/// </summary>
[Table("RolesSistema")]
public class RolSistema
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required]
    [StringLength(40)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Descripcion { get; set; }

    [StringLength(10)]
    public string Icono { get; set; } = "👤";

    /// <summary>true para Admin, Docente, Nutricionista y Estudiante (no se muestran como "nuevos").</summary>
    public bool EsBase { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
