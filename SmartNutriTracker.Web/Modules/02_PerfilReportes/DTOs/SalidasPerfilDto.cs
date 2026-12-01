using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;

public class MedicionDto
{
    public DateTime Fecha { get; set; }
    public double PesoKg { get; set; }
    public double TallaCm { get; set; }
    public double Imc { get; set; }
    public string Clasificacion { get; set; } = string.Empty;
}

/// <summary>Perfil del estudiante con IMC, objetivo e historial (HU-09).</summary>
public class PerfilEstudianteDto
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string Curso { get; set; } = string.Empty;
    public DateTime FechaNacimiento { get; set; }
    public int Edad { get; set; }
    public string Sexo { get; set; } = string.Empty;
    public double PesoKg { get; set; }
    public double TallaCm { get; set; }
    public double Imc { get; set; }
    public string Clasificacion { get; set; } = string.Empty;
    public string Objetivo { get; set; } = string.Empty;
    public string? Observaciones { get; set; }
    public List<MedicionDto> Historial { get; set; } = new();

    public static PerfilEstudianteDto Desde(PerfilEstudiante p) => new()
    {
        Id = p.Id,
        UsuarioId = p.UsuarioId,
        NombreCompleto = p.NombreCompleto,
        Documento = p.Documento,
        Curso = p.Curso,
        FechaNacimiento = p.FechaNacimiento,
        Edad = p.Edad,
        Sexo = p.Sexo,
        PesoKg = p.PesoKg,
        TallaCm = p.TallaCm,
        Imc = p.Imc,
        Clasificacion = p.Clasificacion,
        Objetivo = p.Objetivo,
        Observaciones = p.Observaciones,
        Historial = p.Mediciones
            .OrderByDescending(m => m.FechaMedicion)
            .Select(m => new MedicionDto
            {
                Fecha = m.FechaMedicion,
                PesoKg = m.PesoKg,
                TallaCm = m.TallaCm,
                Imc = m.Imc,
                Clasificacion = m.Clasificacion
            })
            .ToList()
    };
}

/// <summary>Resumen de un estudiante para listados y dashboard.</summary>
public class EstudianteResumenDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string Objetivo { get; set; } = string.Empty;
    public int Edad { get; set; }
    public double PesoKg { get; set; }
    public double TallaCm { get; set; }
    public double Imc { get; set; }
    public string Clasificacion { get; set; } = string.Empty;
    public string Riesgo { get; set; } = string.Empty;
    public DateTime? UltimaMedicion { get; set; }
    public int? DiasSinMedir { get; set; }
}

public class CursoResumenDto
{
    public string Curso { get; set; } = string.Empty;
    public int Total { get; set; }
    public int BajoPeso { get; set; }
    public int Normal { get; set; }
    public int Sobrepeso { get; set; }
    public int Obesidad { get; set; }
    public double ImcPromedio { get; set; }
}

public class AlertaDto
{
    public int EstudianteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string Nivel { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;
}

/// <summary>Estado general de los estudiantes del docente (HU-12).</summary>
public class DashboardDto
{
    public int TotalEstudiantes { get; set; }
    public int MedidosEstaSemana { get; set; }
    public int EnRiesgo { get; set; }
    public int MedicionDesactualizada { get; set; }
    public double ImcPromedio { get; set; }
    public Dictionary<string, int> PorClasificacion { get; set; } = new();
    public List<CursoResumenDto> Cursos { get; set; } = new();
    public List<AlertaDto> Alertas { get; set; } = new();
    public List<EstudianteResumenDto> Estudiantes { get; set; } = new();
}

public class FilaReporteSemanalDto
{
    public int PerfilId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string Objetivo { get; set; } = string.Empty;
    public double? PesoInicial { get; set; }
    public double PesoFinal { get; set; }
    public double? VariacionKg { get; set; }
    public double ImcFinal { get; set; }
    public string Clasificacion { get; set; } = string.Empty;
    public int MedicionesSemana { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Observacion { get; set; } = string.Empty;
}

/// <summary>Reporte nutricional semanal automático (HU-11).</summary>
public class ReporteSemanalDto
{
    public DateTime Inicio { get; set; } = DateTime.Today;
    public DateTime Fin { get; set; } = DateTime.Today;
    public int TotalEstudiantes { get; set; }
    public int ConMedicion { get; set; }
    public int SinMedicion { get; set; }
    public int EnRiesgo { get; set; }
    public List<FilaReporteSemanalDto> Filas { get; set; } = new();
}
