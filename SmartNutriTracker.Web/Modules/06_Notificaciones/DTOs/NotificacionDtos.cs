using System.ComponentModel.DataAnnotations;

namespace SmartNutriTracker.Web.Modules.Notificaciones.DTOs;

public class NotificacionDto
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Severidad { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public string? Enlace { get; set; }
    public int? PerfilEstudianteId { get; set; }
    public string Origen { get; set; } = string.Empty;
    public bool Leida { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaLectura { get; set; }
}

/// <summary>Notificación creada a mano (o simulada para probar el centro de alertas).</summary>
public class NotificacionCrearDto
{
    [Required, RegularExpression("Alerta|Recordatorio", ErrorMessage = "El tipo debe ser Alerta o Recordatorio.")]
    public string Tipo { get; set; } = "Alerta";

    [Required, RegularExpression("Alta|Media|Info", ErrorMessage = "La severidad debe ser Alta, Media o Info.")]
    public string Severidad { get; set; } = "Media";

    [Required(ErrorMessage = "Escribe un título."), StringLength(120, MinimumLength = 3)]
    public string Titulo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe el mensaje."), StringLength(600, MinimumLength = 3)]
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>"yo" (simulación), "estudiantes" (todos los estudiantes con cuenta) o el Id de un perfil de estudiante.</summary>
    public string Destino { get; set; } = "yo";
}

public class ResumenNotificacionesDto
{
    public int Total { get; set; }
    public int NoLeidas { get; set; }
    public int AlertasNoLeidas { get; set; }
    public int RecordatoriosNoLeidos { get; set; }
}

public class DestinoDto
{
    public string Valor { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
}

public class LogDto
{
    public long Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Nivel { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public string? Metodo { get; set; }
    public string? Ruta { get; set; }
    public int? CodigoEstado { get; set; }
    public int? DuracionMs { get; set; }
    public string? Usuario { get; set; }
    public string? TraceId { get; set; }
    public string? Excepcion { get; set; }
}

public class FiltroLogsDto
{
    public string? Nivel { get; set; }
    public string? Texto { get; set; }
    public bool SoloApi { get; set; }
    public int Cantidad { get; set; } = 200;
}
