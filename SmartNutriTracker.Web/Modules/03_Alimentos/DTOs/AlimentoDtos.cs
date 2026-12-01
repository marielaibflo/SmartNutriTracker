using System.ComponentModel.DataAnnotations;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.DTOs;

/// <summary>DTO de lectura: lo que la API y las vistas muestran de un alimento.</summary>
public class AlimentoReadDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Icono { get; set; } = string.Empty;
    public double Calorias { get; set; }
    public double Proteinas { get; set; }
    public double Carbohidratos { get; set; }
    public double Grasas { get; set; }
    public double PorcionSugerida { get; set; }
    public string UnidadPorcion { get; set; } = "g";
    public double? PesoUnidadGramos { get; set; }
    /// <summary>Porción sugerida convertida a gramos.</summary>
    public double PorcionGramos { get; set; }
    public bool EsFavorito { get; set; }
    /// <summary>Verde, Amarillo o Rojo según la densidad calórica por 100 g (HU-15).</summary>
    public string Semaforo { get; set; } = "Verde";
    public bool EsSaludable => Semaforo == "Verde";
    public DateTime FechaRegistro { get; set; }
}

/// <summary>DTO de creación/edición (evita over-posting: el cliente no envía Id, fechas ni favoritos).</summary>
public class AlimentoCreateDto : IValidatableObject
{
    [Required(ErrorMessage = "El nombre del alimento es obligatorio.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Selecciona una categoría.")]
    public string Categoria { get; set; } = string.Empty;

    [Required(ErrorMessage = "Las calorías son obligatorias.")]
    [Range(0, 900, ErrorMessage = "Las calorías deben estar entre 0 y 900 kcal por 100 g.")]
    public double? Calorias { get; set; }

    [Required(ErrorMessage = "Las proteínas son obligatorias.")]
    [Range(0, 100, ErrorMessage = "Las proteínas deben estar entre 0 y 100 g.")]
    public double? Proteinas { get; set; }

    [Required(ErrorMessage = "Los carbohidratos son obligatorios.")]
    [Range(0, 100, ErrorMessage = "Los carbohidratos deben estar entre 0 y 100 g.")]
    public double? Carbohidratos { get; set; }

    [Required(ErrorMessage = "Las grasas son obligatorias.")]
    [Range(0, 100, ErrorMessage = "Las grasas deben estar entre 0 y 100 g.")]
    public double? Grasas { get; set; }

    [Range(0.1, 2000, ErrorMessage = "La porción sugerida debe ser mayor que 0.")]
    public double PorcionSugerida { get; set; } = 100;

    public string UnidadPorcion { get; set; } = "g";

    [Range(1, 2000, ErrorMessage = "El peso por unidad debe estar entre 1 y 2000 g.")]
    public double? PesoUnidadGramos { get; set; }

    [StringLength(16)]
    public string? Icono { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Catalogos.NormalizarCategoria(Categoria) is null)
            yield return new ValidationResult("Selecciona una categoría válida.", new[] { nameof(Categoria) });

        var unidad = Catalogos.NormalizarUnidad(UnidadPorcion);
        if (unidad is null)
            yield return new ValidationResult("La unidad debe ser g, ml o unid.", new[] { nameof(UnidadPorcion) });
        else if (unidad == "unid" && PesoUnidadGramos is null)
            yield return new ValidationResult("Indica cuántos gramos pesa una unidad.", new[] { nameof(PesoUnidadGramos) });

        var sumaMacros = (Proteinas ?? 0) + (Carbohidratos ?? 0) + (Grasas ?? 0);
        if (sumaMacros > 100)
            yield return new ValidationResult(
                "La suma de proteínas, carbohidratos y grasas no puede superar 100 g por cada 100 g de alimento.",
                new[] { nameof(Grasas) });
    }
}

/// <summary>Parámetros de búsqueda del catálogo (búsqueda + filtros avanzados + paginación).</summary>
public class AlimentoFiltroDto
{
    public string? Buscar { get; set; }
    public string? Categoria { get; set; }
    public bool Saludables { get; set; }
    public bool Favoritos { get; set; }
    public double? CaloriasMin { get; set; }
    public double? CaloriasMax { get; set; }
    public double? ProteinasMin { get; set; }
    /// <summary>nombre, calorias_asc, calorias_desc, proteinas_desc, recientes</summary>
    public string? Orden { get; set; }
    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = 10;
}

/// <summary>Resultado paginado que devuelve la API (igual que PagedList de la Práctica 26).</summary>
public class PagedResultDto<T>
{
    public int PageIndex { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public int TotalCount { get; set; }
    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex < TotalPages;
    public List<T> Datos { get; set; } = new();
}
