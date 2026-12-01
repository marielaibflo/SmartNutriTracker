using SmartNutriTracker.Web.Modules.Alimentos.DTOs;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>Arma la ficha nutricional de un estudiante (diagnóstico confirmado, historial y menús asignados).</summary>
public interface INutricionEstudianteService
{
    Task<MiNutricionDto?> PorFichaAsync(int perfilId);
    Task<MiNutricionDto?> PorUsuarioAsync(int usuarioId);
}

public class NutricionEstudianteService : INutricionEstudianteService
{
    private readonly IEvaluacionService _evaluaciones;
    private readonly IMenuService _menus;

    public NutricionEstudianteService(IEvaluacionService evaluaciones, IMenuService menus)
    {
        _evaluaciones = evaluaciones;
        _menus = menus;
    }

    public async Task<MiNutricionDto?> PorFichaAsync(int perfilId)
    {
        var perfil = await _evaluaciones.ObtenerPerfilAsync(perfilId);
        return perfil is null ? null : await ConstruirAsync(perfil.Id, perfil.NombreCompleto, perfil.Curso);
    }

    public async Task<MiNutricionDto?> PorUsuarioAsync(int usuarioId)
    {
        var perfil = await _evaluaciones.ObtenerPerfilPorUsuarioAsync(usuarioId);
        return perfil is null ? null : await ConstruirAsync(perfil.Id, perfil.NombreCompleto, perfil.Curso);
    }

    private async Task<MiNutricionDto> ConstruirAsync(int perfilId, string nombre, string curso) => new()
    {
        PerfilEstudianteId = perfilId,
        Nombre = nombre,
        Curso = curso,
        UltimaEvaluacion = await _evaluaciones.UltimaConfirmadaAsync(perfilId),
        Historial = (await _evaluaciones.HistorialAsync(perfilId)).Where(h => h.Estado == "Confirmado").ToList(),
        Menus = await _menus.ListarAsync(null, null, null, perfilId)
    };
}
