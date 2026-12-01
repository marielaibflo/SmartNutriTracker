using System.ComponentModel.DataAnnotations;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;

namespace SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;

/// <summary>HU-26: datos para calcular el requerimiento (calculadora o datos reales del estudiante).</summary>
public class PerfilCalculoDto
{
    [Range(10, 250, ErrorMessage = "El peso debe estar entre 10 y 250 kg.")]
    public double PesoKg { get; set; }

    [Range(80, 230, ErrorMessage = "La talla debe estar entre 80 y 230 cm.")]
    public double TallaCm { get; set; }

    [Range(5, 25, ErrorMessage = "La edad debe estar entre 5 y 25 años.")]
    public int EdadAnios { get; set; }

    /// <summary>Opcional: edad exacta en meses (si viene, tiene prioridad sobre EdadAnios).</summary>
    public int? EdadMeses { get; set; }

    [Required] public string Sexo { get; set; } = "Femenino";

    /// <summary>Sedentario, Ligero, Moderado o Intenso.</summary>
    public string NivelActividad { get; set; } = "Ligero";

    /// <summary>HU-25: Ganar peso, Mantener peso o Bajar peso (lo asigna el nutricionista).</summary>
    public string Objetivo { get; set; } = "Mantener peso";
}

public record MacroDto(string Nombre, double Gramos, int Porcentaje, double Kcal);

/// <summary>HU-24 / HU-26: resultado del modelo nutricional.</summary>
public class RequerimientoDto
{
    public double Imc { get; set; }
    public double? ZScore { get; set; }
    public string EstadoNutricional { get; set; } = string.Empty;
    public string Referencia { get; set; } = string.Empty;
    public string Objetivo { get; set; } = "Mantener peso";
    public string ObjetivoOrigen { get; set; } = string.Empty;
    public double CaloriasDia { get; set; }
    public MacroDto Proteinas { get; set; } = new("Proteínas", 0, 0, 0);
    public MacroDto Carbohidratos { get; set; } = new("Carbohidratos", 0, 0, 0);
    public MacroDto Grasas { get; set; } = new("Grasas", 0, 0, 0);
    public Dictionary<string, double> CaloriasPorComida { get; set; } = new();
    public int VasosAgua { get; set; }
    /// <summary>Estrategia según el IMC: qué priorizar y qué limitar.</summary>
    public string Estrategia { get; set; } = string.Empty;
    public List<string> Priorizar { get; set; } = new();
    public List<string> Limitar { get; set; } = new();
    public List<string> Consejos { get; set; } = new();
    public List<string> Advertencias { get; set; } = new();
    /// <summary>true si el estado requiere control médico (delgadez severa u obesidad).</summary>
    public bool RequiereMedico { get; set; }
}

/// <summary>HU-23: una comida del menú recomendado.</summary>
public class ComidaRecomendadaDto
{
    public string TipoComida { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public double CaloriasMeta { get; set; }
    public List<MenuItemDto> Items { get; set; } = new();
    public ResumenNutricionalDto Resumen { get; set; } = new();
}

public class MenuRecomendadoDto
{
    public int? PerfilEstudianteId { get; set; }
    public string? Estudiante { get; set; }
    public DateTime Fecha { get; set; }
    public int Opcion { get; set; }
    public RequerimientoDto Requerimiento { get; set; } = new();
    public List<ComidaRecomendadaDto> Comidas { get; set; } = new();
    public double CaloriasTotales { get; set; }
    public double ProteinasTotales { get; set; }
    public double CarbohidratosTotales { get; set; }
    public double GrasasTotales { get; set; }
    public List<string> AlimentosExcluidos { get; set; } = new();
    public string? Alergias { get; set; }
    public bool BasadoEnEvaluacion { get; set; }
}

public class EstudianteRecomendacionDto
{
    public int PerfilEstudianteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public string Objetivo { get; set; } = string.Empty;
    public bool TieneEvaluacion { get; set; }
}
