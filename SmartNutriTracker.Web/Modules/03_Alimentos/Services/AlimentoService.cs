using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>HU-14 y HU-15: registrar, consultar, editar y eliminar alimentos.</summary>
public interface IAlimentoService
{
    Task<PagedResultDto<AlimentoReadDto>> BuscarAsync(AlimentoFiltroDto filtro);
    Task<AlimentoReadDto?> ObtenerAsync(int id);
    Task<List<AlimentoReadDto>> ListarTodosAsync();
    Task<ResultadoServicio<AlimentoReadDto>> CrearAsync(AlimentoCreateDto dto, string? usuario);
    Task<ResultadoServicio<AlimentoReadDto>> ActualizarAsync(int id, AlimentoCreateDto dto, string? usuario);
    Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario);
    Task<ResultadoServicio<AlimentoReadDto>> AlternarFavoritoAsync(int id);
}

public class AlimentoService : IAlimentoService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AlimentoService> _logger;

    public AlimentoService(IUnitOfWork unitOfWork, ILogger<AlimentoService> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResultDto<AlimentoReadDto>> BuscarAsync(AlimentoFiltroDto filtro)
    {
        var pagina = await _unitOfWork.Alimentos.BuscarAsync(filtro);
        return new PagedResultDto<AlimentoReadDto>
        {
            PageIndex = pagina.PageIndex,
            PageSize = pagina.PageSize,
            TotalPages = pagina.TotalPages,
            TotalCount = pagina.TotalCount,
            Datos = pagina.Items.Select(a => a.ToReadDto()).ToList()
        };
    }

    public async Task<AlimentoReadDto?> ObtenerAsync(int id) =>
        (await _unitOfWork.Alimentos.ObtenerPorIdAsync(id))?.ToReadDto();

    public async Task<List<AlimentoReadDto>> ListarTodosAsync() =>
        (await _unitOfWork.Alimentos.ObtenerParaSelectorAsync()).Select(a => a.ToReadDto()).ToList();

    public async Task<ResultadoServicio<AlimentoReadDto>> CrearAsync(AlimentoCreateDto dto, string? usuario)
    {
        if (await _unitOfWork.Alimentos.ExisteNombreAsync(dto.Nombre))
            return ResultadoServicio<AlimentoReadDto>.Invalido(nameof(dto.Nombre), $"Ya existe un alimento llamado \"{dto.Nombre.Trim()}\".");

        var alimento = new Alimento { FechaRegistro = DateTime.Now, RegistradoPor = usuario };
        dto.AplicarA(alimento);

        await _unitOfWork.Alimentos.AgregarAsync(alimento);
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Alimento creado: {Nombre} (Id {Id}) por {Usuario}", alimento.Nombre, alimento.Id, usuario);
        return ResultadoServicio<AlimentoReadDto>.Ok(alimento.ToReadDto(), "Alimento registrado correctamente.");
    }

    public async Task<ResultadoServicio<AlimentoReadDto>> ActualizarAsync(int id, AlimentoCreateDto dto, string? usuario)
    {
        var alimento = await _unitOfWork.Alimentos.ObtenerPorIdAsync(id);
        if (alimento is null)
            return ResultadoServicio<AlimentoReadDto>.NoEncontrado("Alimento no encontrado.");

        if (await _unitOfWork.Alimentos.ExisteNombreAsync(dto.Nombre, id))
            return ResultadoServicio<AlimentoReadDto>.Invalido(nameof(dto.Nombre), $"Ya existe otro alimento llamado \"{dto.Nombre.Trim()}\".");

        dto.AplicarA(alimento);
        alimento.FechaModificacion = DateTime.Now;
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Alimento actualizado: {Nombre} (Id {Id}) por {Usuario}", alimento.Nombre, id, usuario);
        return ResultadoServicio<AlimentoReadDto>.Ok(alimento.ToReadDto(), "Alimento actualizado correctamente.");
    }

    public async Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario)
    {
        var alimento = await _unitOfWork.Alimentos.ObtenerPorIdAsync(id);
        if (alimento is null)
            return ResultadoServicio<bool>.NoEncontrado("Alimento no encontrado.");

        var usos = await _unitOfWork.Alimentos.ContarUsoEnMenusAsync(id);
        if (usos > 0)
            return ResultadoServicio<bool>.Conflicto(
                $"No se puede eliminar \"{alimento.Nombre}\" porque se usa en {usos} menú(s). Quítalo de esos menús primero.");

        _unitOfWork.Alimentos.Eliminar(alimento);
        await _unitOfWork.CompletarAsync();

        _logger.LogWarning("[EQUIPO 3] Alimento eliminado: {Nombre} (Id {Id}) por {Usuario}", alimento.Nombre, id, usuario);
        return ResultadoServicio<bool>.Ok(true, "Alimento eliminado correctamente.");
    }

    public async Task<ResultadoServicio<AlimentoReadDto>> AlternarFavoritoAsync(int id)
    {
        var alimento = await _unitOfWork.Alimentos.ObtenerPorIdAsync(id);
        if (alimento is null)
            return ResultadoServicio<AlimentoReadDto>.NoEncontrado("Alimento no encontrado.");

        alimento.EsFavorito = !alimento.EsFavorito;
        await _unitOfWork.CompletarAsync();
        return ResultadoServicio<AlimentoReadDto>.Ok(alimento.ToReadDto(),
            alimento.EsFavorito ? "Agregado a favoritos." : "Quitado de favoritos.");
    }
}
