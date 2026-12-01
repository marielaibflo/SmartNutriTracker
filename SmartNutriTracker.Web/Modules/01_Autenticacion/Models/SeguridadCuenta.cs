using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Models;

/// <summary>
/// Estado de seguridad de cada cuenta (Equipo 1). Se guarda aparte de Usuarios para no cambiar la tabla del núcleo.
/// - Bloqueo temporal tras varios intentos fallidos.
/// - Cambio obligatorio de contraseña cuando otra persona la asignó (admin, docente o restablecimiento).
/// - Vínculo con la cuenta de Google.
/// </summary>
[Table("SeguridadCuentas")]
[Index(nameof(GoogleId), IsUnique = true)]
public class SeguridadCuenta
{
    /// <summary>Mismo Id que Usuarios.Id (relación 1 a 1).</summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int UsuarioId { get; set; }

    public int IntentosFallidos { get; set; }

    public DateTime? BloqueadoHastaUtc { get; set; }

    /// <summary>
    /// Hash de la última contraseña que eligió la propia persona. Si el hash actual de Usuarios es distinto,
    /// alguien más la asignó y se exige cambiarla al entrar.
    /// </summary>
    public string? HashElegidoPorUsuario { get; set; }

    /// <summary>Identificador "sub" de Google, si la persona vinculó su cuenta.</summary>
    [StringLength(64)]
    public string? GoogleId { get; set; }

    public DateTime? UltimoAccesoUtc { get; set; }

    public DateTime? UltimoCambioPasswordUtc { get; set; }
}
