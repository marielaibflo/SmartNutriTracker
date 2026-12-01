using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>HU-16 y HU-17: crear menús diarios y calcular su resumen nutricional.</summary>
public interface IMenuService
{
    Task<List<MenuCardDto>> ListarAsync(string? tipoComida, string? buscar, string? semaforo, int? estudianteId);
    Task<MenuReadDto?> ObtenerAsync(int id);
    Task<ResultadoServicio<ResumenNutricionalDto>> CalcularAsync(CalcularMenuDto dto);
    Task<ResultadoServicio<MenuReadDto>> CrearAsync(MenuCreateDto dto, string? usuario);
    Task<ResultadoServicio<MenuReadDto>> ActualizarAsync(int id, MenuCreateDto dto, string? usuario);
    Task<ResultadoServicio<MenuReadDto>> ClonarAsync(int id, string? usuario);
    Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario);
}

public class MenuService : IMenuService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<MenuService> _logger;

    public MenuService(IUnitOfWork unitOfWork, ILogger<MenuService> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<List<MenuCardDto>> ListarAsync(string? tipoComida, string? buscar, string? semaforo, int? estudianteId)
    {
        var tipo = Catalogos.NormalizarTipoComida(tipoComida);
        var menus = await _unitOfWork.Menus.ListarAsync(tipo, buscar, estudianteId);
        var hoy = DateTime.Now;
        var calorias = await CaloriasPorEstudianteAsync();
        var tarjetas = menus.Select(m => m.ToCardDto(hoy, Calorias(calorias, m.PerfilEstudianteId))).ToList();

        if (!string.IsNullOrWhiteSpace(semaforo))
            tarjetas = tarjetas.Where(t => string.Equals(t.Semaforo, semaforo, StringComparison.OrdinalIgnoreCase)).ToList();

        return tarjetas;
    }

    public async Task<MenuReadDto?> ObtenerAsync(int id)
    {
        var menu = await _unitOfWork.Menus.ObtenerConDetallesAsync(id);
        if (menu is null) return null;
        var calorias = menu.PerfilEstudianteId is int pid
            ? (await _unitOfWork.Evaluaciones.UltimaConfirmadaAsync(pid))?.CaloriasObjetivo
            : null;
        return menu.ToReadDto(calorias);
    }

    public async Task<ResultadoServicio<ResumenNutricionalDto>> CalcularAsync(CalcularMenuDto dto)
    {
        var (items, error) = await ConstruirItemsAsync(dto.Items);
        if (error is not null) return ResultadoServicio<ResumenNutricionalDto>.Invalido("Items", error);

        var calculados = items.Select(x => NutricionCalculadora.CalcularItem(x.Alimento, x.Cantidad, x.Unidad));

        // Rangos personalizados si el menú es para un estudiante con diagnóstico confirmado
        double? caloriasDia = null;
        string? nombre = null;
        if (dto.PerfilEstudianteId is int pid)
        {
            caloriasDia = (await _unitOfWork.Evaluaciones.UltimaConfirmadaAsync(pid))?.CaloriasObjetivo;
            nombre = (await _unitOfWork.Evaluaciones.ObtenerPerfilAsync(pid))?.NombreCompleto;
        }
        return ResultadoServicio<ResumenNutricionalDto>.Ok(NutricionCalculadora.CalcularResumen(dto.TipoComida, calculados, caloriasDia, nombre));
    }

    public async Task<ResultadoServicio<MenuReadDto>> CrearAsync(MenuCreateDto dto, string? usuario)
    {
        var validacion = await ValidarReferenciasAsync(dto);
        if (validacion is not null) return validacion;

        var (items, error) = await ConstruirItemsAsync(dto.Items);
        if (error is not null) return ResultadoServicio<MenuReadDto>.Invalido(nameof(dto.Items), error);

        var menu = new MenuDiario
        {
            FechaCreacion = DateTime.Now,
            CreadoPor = usuario
        };
        AplicarDatos(menu, dto);
        menu.Detalles = CrearDetalles(items);

        await _unitOfWork.Menus.AgregarAsync(menu);
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Menú creado: {Nombre} (Id {Id}, {Tipo}) por {Usuario}", menu.Nombre, menu.Id, menu.TipoComida, usuario);
        return ResultadoServicio<MenuReadDto>.Ok((await ObtenerAsync(menu.Id))!, "Menú guardado correctamente.");
    }

    public async Task<ResultadoServicio<MenuReadDto>> ActualizarAsync(int id, MenuCreateDto dto, string? usuario)
    {
        var menu = await _unitOfWork.Menus.ObtenerConDetallesAsync(id, tracking: true);
        if (menu is null) return ResultadoServicio<MenuReadDto>.NoEncontrado("Menú no encontrado.");

        var validacion = await ValidarReferenciasAsync(dto);
        if (validacion is not null) return validacion;

        var (items, error) = await ConstruirItemsAsync(dto.Items);
        if (error is not null) return ResultadoServicio<MenuReadDto>.Invalido(nameof(dto.Items), error);

        AplicarDatos(menu, dto);
        menu.FechaModificacion = DateTime.Now;

        // Se reemplazan los detalles dentro de la misma unidad de trabajo (una sola transacción).
        menu.Detalles.Clear();
        foreach (var d in CrearDetalles(items)) menu.Detalles.Add(d);

        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Menú actualizado: {Nombre} (Id {Id}) por {Usuario}", menu.Nombre, id, usuario);
        return ResultadoServicio<MenuReadDto>.Ok((await ObtenerAsync(id))!, "Menú actualizado correctamente.");
    }

    public async Task<ResultadoServicio<MenuReadDto>> ClonarAsync(int id, string? usuario)
    {
        var original = await _unitOfWork.Menus.ObtenerConDetallesAsync(id);
        if (original is null) return ResultadoServicio<MenuReadDto>.NoEncontrado("Menú no encontrado.");

        var copia = new MenuDiario
        {
            Nombre = NombreCopia(original.Nombre),
            Fecha = DateTime.Today,
            TipoComida = original.TipoComida,
            PerfilEstudianteId = original.PerfilEstudianteId,
            Observaciones = original.Observaciones,
            FechaCreacion = DateTime.Now,
            CreadoPor = usuario,
            Detalles = original.Detalles.Select(d => new MenuDetalle
            {
                AlimentoId = d.AlimentoId,
                Cantidad = d.Cantidad,
                Unidad = d.Unidad,
                Gramos = d.Gramos,
                Orden = d.Orden
            }).ToList()
        };

        await _unitOfWork.Menus.AgregarAsync(copia);
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Menú clonado: {Original} → {Copia} (Id {Id}) por {Usuario}", original.Nombre, copia.Nombre, copia.Id, usuario);
        return ResultadoServicio<MenuReadDto>.Ok((await ObtenerAsync(copia.Id))!, "Menú clonado correctamente.");
    }

    public async Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario)
    {
        var menu = await _unitOfWork.Menus.ObtenerPorIdAsync(id);
        if (menu is null) return ResultadoServicio<bool>.NoEncontrado("Menú no encontrado.");

        _unitOfWork.Menus.Eliminar(menu); // Los detalles se eliminan en cascada.
        await _unitOfWork.CompletarAsync();

        _logger.LogWarning("[EQUIPO 3] Menú eliminado: {Nombre} (Id {Id}) por {Usuario}", menu.Nombre, id, usuario);
        return ResultadoServicio<bool>.Ok(true, "Menú eliminado correctamente.");
    }

    // ------------------------------------------------------------------

    private async Task<ResultadoServicio<MenuReadDto>?> ValidarReferenciasAsync(MenuCreateDto dto)
    {
        if (dto.PerfilEstudianteId is int estId && !await _unitOfWork.Menus.ExisteEstudianteAsync(estId))
            return ResultadoServicio<MenuReadDto>.Invalido(nameof(dto.PerfilEstudianteId), "El estudiante seleccionado no existe.");
        return null;
    }

    private async Task<(List<(Alimento Alimento, double Cantidad, string Unidad)> Items, string? Error)> ConstruirItemsAsync(List<MenuItemDto> items)
    {
        var resultado = new List<(Alimento, double, string)>();
        if (items.Count == 0) return (resultado, null);

        var alimentos = await _unitOfWork.Alimentos.ObtenerPorIdsAsync(items.Select(i => i.AlimentoId));
        foreach (var item in items)
        {
            var alimento = alimentos.FirstOrDefault(a => a.Id == item.AlimentoId);
            if (alimento is null) return (resultado, $"El alimento con Id {item.AlimentoId} no existe.");
            if (item.Cantidad <= 0) return (resultado, $"La cantidad de {alimento.Nombre} debe ser mayor que 0.");
            resultado.Add((alimento, item.Cantidad, Catalogos.NormalizarUnidad(item.Unidad) ?? "g"));
        }
        return (resultado, null);
    }

    private static List<MenuDetalle> CrearDetalles(List<(Alimento Alimento, double Cantidad, string Unidad)> items) =>
        items.Select((x, i) => new MenuDetalle
        {
            AlimentoId = x.Alimento.Id,
            Cantidad = x.Cantidad,
            Unidad = x.Unidad,
            Gramos = Math.Round(NutricionCalculadora.ConvertirAGramos(x.Alimento, x.Cantidad, x.Unidad), 1),
            Orden = i
        }).ToList();

    private static void AplicarDatos(MenuDiario menu, MenuCreateDto dto)
    {
        menu.Nombre = dto.Nombre.Trim();
        menu.Fecha = (dto.Fecha ?? DateTime.Today).Date;
        menu.TipoComida = Catalogos.NormalizarTipoComida(dto.TipoComida) ?? "Desayuno";
        menu.PerfilEstudianteId = dto.PerfilEstudianteId;
        menu.Observaciones = string.IsNullOrWhiteSpace(dto.Observaciones) ? null : dto.Observaciones.Trim();
    }

    private static string NombreCopia(string nombre)
    {
        var baseNombre = nombre.EndsWith(" (copia)") ? nombre : nombre + " (copia)";
        return baseNombre.Length > 100 ? baseNombre[..100] : baseNombre;
    }

    private async Task<Dictionary<int, double>> CaloriasPorEstudianteAsync() =>
        (await _unitOfWork.Evaluaciones.UltimasPorEstudianteAsync(soloConfirmadas: true))
            .ToDictionary(kv => kv.Key, kv => kv.Value.CaloriasObjetivo);

    private static double? Calorias(Dictionary<int, double> dic, int? perfilId) =>
        perfilId is int id && dic.TryGetValue(id, out var k) ? k : null;
}
