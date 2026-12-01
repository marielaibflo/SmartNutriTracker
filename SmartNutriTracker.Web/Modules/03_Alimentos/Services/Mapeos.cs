using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>
/// Mapeo entidad ↔ DTO (equivalente al perfil de AutoMapper de la Práctica 26).
/// Se hace manual para no agregar paquetes NuGet al .csproj compartido por los 6 equipos.
/// </summary>
public static class Mapeos
{
    public static AlimentoReadDto ToReadDto(this Alimento a) => new()
    {
        Id = a.Id,
        Nombre = a.Nombre,
        Categoria = a.Categoria,
        Icono = a.Icono,
        Calorias = a.Calorias,
        Proteinas = a.Proteinas,
        Carbohidratos = a.Carbohidratos,
        Grasas = a.Grasas,
        PorcionSugerida = a.PorcionSugerida,
        UnidadPorcion = a.UnidadPorcion,
        PesoUnidadGramos = a.PesoUnidadGramos,
        PorcionGramos = Math.Round(NutricionCalculadora.PorcionEnGramos(a), 1),
        EsFavorito = a.EsFavorito,
        Semaforo = NutricionCalculadora.SemaforoAlimento(a.Calorias, a.Grasas),
        FechaRegistro = a.FechaRegistro
    };

    /// <summary>Copia los datos del DTO a la entidad (crear o editar).</summary>
    public static void AplicarA(this AlimentoCreateDto dto, Alimento a)
    {
        var categoria = Catalogos.NormalizarCategoria(dto.Categoria) ?? "Otros";
        var unidad = Catalogos.NormalizarUnidad(dto.UnidadPorcion) ?? "g";
        var categoriaCambio = a.Categoria != categoria;

        a.Nombre = dto.Nombre.Trim();
        a.Categoria = categoria;
        a.Calorias = Math.Round(dto.Calorias ?? 0, 1);
        a.Proteinas = Math.Round(dto.Proteinas ?? 0, 1);
        a.Carbohidratos = Math.Round(dto.Carbohidratos ?? 0, 1);
        a.Grasas = Math.Round(dto.Grasas ?? 0, 1);
        a.PorcionSugerida = dto.PorcionSugerida;
        a.UnidadPorcion = unidad;
        a.PesoUnidadGramos = unidad == "unid" ? dto.PesoUnidadGramos : null;

        if (!string.IsNullOrWhiteSpace(dto.Icono))
            a.Icono = dto.Icono.Trim();
        else if (string.IsNullOrWhiteSpace(a.Icono) || a.Icono == "🍽️" || categoriaCambio)
            a.Icono = Catalogos.IconoPorCategoria(categoria);
    }

    /// <param name="caloriasDia">Requerimiento diario del estudiante asignado (rangos personalizados) o null.</param>
    public static MenuReadDto ToReadDto(this MenuDiario m, double? caloriasDia = null)
    {
        var items = m.Detalles
            .Where(d => d.Alimento != null)
            .OrderBy(d => d.Orden)
            .Select(d => NutricionCalculadora.CalcularItem(d.Alimento!, d.Cantidad, d.Unidad))
            .ToList();

        return new MenuReadDto
        {
            Id = m.Id,
            Nombre = m.Nombre,
            Fecha = m.Fecha,
            TipoComida = m.TipoComida,
            PerfilEstudianteId = m.PerfilEstudianteId,
            EstudianteNombre = m.Estudiante?.NombreCompleto,
            Observaciones = m.Observaciones,
            FechaCreacion = m.FechaCreacion,
            FechaModificacion = m.FechaModificacion,
            CreadoPor = m.CreadoPor,
            Items = items,
            Resumen = NutricionCalculadora.CalcularResumen(m.TipoComida, items, caloriasDia, m.Estudiante?.NombreCompleto)
        };
    }

    public static MenuCardDto ToCardDto(this MenuDiario m, DateTime hoy, double? caloriasDia = null)
    {
        var dto = m.ToReadDto(caloriasDia);
        var inicioSemana = hoy.Date.AddDays(-(((int)hoy.DayOfWeek + 6) % 7)); // lunes

        var estado = "Estandar";
        if (m.Fecha.Date >= inicioSemana && m.Fecha.Date <= hoy.Date) estado = "UsadoSemana";
        else if (m.FechaCreacion >= hoy.AddDays(-2)) estado = "Nuevo";

        return new MenuCardDto
        {
            Id = m.Id,
            Nombre = m.Nombre,
            Fecha = m.Fecha,
            TipoComida = m.TipoComida,
            EstudianteNombre = dto.EstudianteNombre,
            AlimentosTexto = string.Join(", ", dto.Items.Select(i => i.Nombre)),
            CantidadAlimentos = dto.Items.Count,
            TotalCalorias = dto.Resumen.Calorias.Valor,
            Semaforo = dto.Resumen.Semaforo,
            Estado = estado
        };
    }
}
