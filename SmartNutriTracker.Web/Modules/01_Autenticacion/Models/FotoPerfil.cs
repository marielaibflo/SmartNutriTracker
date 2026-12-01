using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Models;

/// <summary>
/// Foto de perfil de cualquier usuario (todos los roles). Se guarda dentro de la base de datos
/// (Supabase en la nube), así se ve igual desde cualquier computadora del grupo.
/// </summary>
[Table("FotosPerfil")]
public class FotoPerfil
{
    /// <summary>Mismo Id que Usuarios.Id (1 foto por usuario).</summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int UsuarioId { get; set; }

    [Required]
    public byte[] Datos { get; set; } = Array.Empty<byte>();

    [Required]
    [StringLength(30)]
    public string TipoContenido { get; set; } = "image/jpeg";

    public int TamanoBytes { get; set; }

    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;
}
