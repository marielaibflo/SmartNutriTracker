using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>
/// Evaluación nutricional que hace el nutricionista: hábitos, diagnóstico (IMC para la edad OMS) y
/// requerimiento diario que luego adapta los menús. El estudiante solo la consulta.
/// </summary>
public interface IEvaluacionService
{
    Task<List<EstudianteNutricionDto>> ListarEstudiantesAsync(string? buscar);
    Task<List<EstudianteOpcionDto>> OpcionesEstudiantesAsync();
    Task<ResultadoServicio<EvaluacionCalculoDto>> CalcularAsync(EvaluacionInputDto dto);
    Task<EvaluacionReadDto?> ObtenerAsync(int id);
    Task<List<EvaluacionResumenDto>> HistorialAsync(int perfilId);
    Task<EvaluacionReadDto?> UltimaConfirmadaAsync(int perfilId);
    Task<double?> CaloriasObjetivoAsync(int? perfilId);
    Task<Dictionary<int, double>> CaloriasObjetivoPorEstudianteAsync();
    Task<ResultadoServicio<EvaluacionReadDto>> CrearAsync(EvaluacionInputDto dto, string? usuario, int usuarioId);
    Task<ResultadoServicio<EvaluacionReadDto>> ActualizarAsync(int id, EvaluacionInputDto dto, string? usuario, int usuarioId);
    Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario);
    Task<PerfilEstudiante?> ObtenerPerfilAsync(int perfilId);
    Task<PerfilEstudiante?> ObtenerPerfilPorUsuarioAsync(int usuarioId);
}

public class EvaluacionService : IEvaluacionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<EvaluacionService> _logger;

    public EvaluacionService(IUnitOfWork unitOfWork, ILogger<EvaluacionService> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<List<EstudianteNutricionDto>> ListarEstudiantesAsync(string? buscar)
    {
        var perfiles = await _unitOfWork.Evaluaciones.ListarPerfilesAsync(buscar);
        var ultimas = await _unitOfWork.Evaluaciones.UltimasPorEstudianteAsync(soloConfirmadas: false);
        var menus = await _unitOfWork.Evaluaciones.ContarMenusPorEstudianteAsync();

        return perfiles.Select(p =>
        {
            ultimas.TryGetValue(p.Id, out var e);
            return new EstudianteNutricionDto
            {
                PerfilEstudianteId = p.Id,
                Nombre = p.NombreCompleto,
                Curso = p.Curso,
                Edad = CalculosNutricionales.CalcularEdad(p.FechaNacimiento),
                Sexo = p.Sexo,
                TieneCuenta = p.UsuarioId != null,
                UsuarioId = p.UsuarioId,
                UltimaEvaluacionId = e?.Id,
                FechaUltimaEvaluacion = e?.Fecha,
                EstadoEvaluacion = e?.Estado,
                EstadoNutricional = e?.EstadoNutricional,
                ZScoreImc = e?.ZScoreImc,
                PuntajeHabitos = e?.PuntajeHabitos,
                CaloriasObjetivo = e?.CaloriasObjetivo,
                MenusAsignados = menus.TryGetValue(p.Id, out var n) ? n : 0
            };
        }).ToList();
    }

    public async Task<List<EstudianteOpcionDto>> OpcionesEstudiantesAsync()
    {
        var perfiles = await _unitOfWork.Evaluaciones.ListarPerfilesAsync(null);
        var confirmadas = await _unitOfWork.Evaluaciones.UltimasPorEstudianteAsync(soloConfirmadas: true);
        return perfiles.OrderBy(p => p.NombreCompleto).Select(p =>
        {
            confirmadas.TryGetValue(p.Id, out var e);
            return new EstudianteOpcionDto
            {
                Id = p.Id,
                Nombre = p.NombreCompleto,
                Curso = p.Curso,
                EstadoNutricional = e?.EstadoNutricional,
                ObjetivoNutricional = e?.ObjetivoNutricional,
                CaloriasObjetivo = e?.CaloriasObjetivo,
                AlergiasRestricciones = e?.AlergiasRestricciones
            };
        }).ToList();
    }

    public async Task<ResultadoServicio<EvaluacionCalculoDto>> CalcularAsync(EvaluacionInputDto dto)
    {
        var perfil = await _unitOfWork.Evaluaciones.ObtenerPerfilAsync(dto.PerfilEstudianteId);
        if (perfil is null) return ResultadoServicio<EvaluacionCalculoDto>.Invalido(nameof(dto.PerfilEstudianteId), "El estudiante no existe.");
        return ResultadoServicio<EvaluacionCalculoDto>.Ok(Calcular(dto, perfil));
    }

    /// <summary>Aplica las reglas de DiagnosticoNutricional al formulario.</summary>
    public static EvaluacionCalculoDto Calcular(EvaluacionInputDto dto, PerfilEstudiante perfil)
    {
        var fecha = (dto.Fecha ?? DateTime.Today).Date;
        var (imc, meses, z, estado, referencia) = DiagnosticoNutricional.EvaluarImc(
            dto.PesoKg ?? perfil.PesoKg, dto.TallaCm ?? perfil.TallaCm, perfil.FechaNacimiento, perfil.Sexo, fecha);

        var edad = meses / 12;
        var habitos = DiagnosticoNutricional.EvaluarHabitos(dto, edad);
        var puntaje = DiagnosticoNutricional.PuntajeHabitos(habitos);
        var estadoParaCalorias = estado == "Sin referencia" ? "Normal" : estado;
        var calorias = DiagnosticoNutricional.EstimarCalorias(dto.PesoKg ?? perfil.PesoKg, dto.TallaCm ?? perfil.TallaCm, meses, perfil.Sexo, dto.NivelActividad, estadoParaCalorias);
        var objetivo = DiagnosticoNutricional.ObjetivoPara(estadoParaCalorias);
        var caloriasUsadas = dto.CaloriasObjetivo ?? calorias;

        return new EvaluacionCalculoDto
        {
            Imc = imc,
            EdadMeses = meses,
            ZScoreImc = z,
            EstadoNutricional = estado,
            Referencia = referencia,
            Habitos = habitos,
            PuntajeHabitos = puntaje,
            CaloriasSugeridas = calorias,
            ObjetivoSugerido = objetivo,
            DiagnosticoSugerido = DiagnosticoNutricional.RedactarDiagnostico(estado, imc, z, referencia, puntaje, habitos,
                dto.ObjetivoNutricional ?? objetivo, caloriasUsadas),
            IndicacionesSugeridas = DiagnosticoNutricional.RedactarIndicaciones(habitos),
            CaloriasPorComida = DiagnosticoNutricional.DistribucionComidas.ToDictionary(kv => kv.Key, kv => Math.Round(caloriasUsadas * kv.Value))
        };
    }

    public async Task<EvaluacionReadDto?> ObtenerAsync(int id)
    {
        var e = await _unitOfWork.Evaluaciones.ObtenerConEstudianteAsync(id);
        return e is null ? null : ToReadDto(e);
    }

    public async Task<List<EvaluacionResumenDto>> HistorialAsync(int perfilId) =>
        (await _unitOfWork.Evaluaciones.ListarPorEstudianteAsync(perfilId)).Select(e => new EvaluacionResumenDto
        {
            Id = e.Id,
            Fecha = e.Fecha,
            PesoKg = e.PesoKg,
            Imc = e.Imc,
            ZScoreImc = e.ZScoreImc,
            EstadoNutricional = e.EstadoNutricional,
            PuntajeHabitos = e.PuntajeHabitos,
            Estado = e.Estado
        }).ToList();

    public async Task<EvaluacionReadDto?> UltimaConfirmadaAsync(int perfilId)
    {
        var ultima = await _unitOfWork.Evaluaciones.UltimaConfirmadaAsync(perfilId);
        return ultima is null ? null : await ObtenerAsync(ultima.Id);
    }

    public async Task<double?> CaloriasObjetivoAsync(int? perfilId)
    {
        if (perfilId is not int id) return null;
        return (await _unitOfWork.Evaluaciones.UltimaConfirmadaAsync(id))?.CaloriasObjetivo;
    }

    public async Task<Dictionary<int, double>> CaloriasObjetivoPorEstudianteAsync() =>
        (await _unitOfWork.Evaluaciones.UltimasPorEstudianteAsync(soloConfirmadas: true))
            .ToDictionary(kv => kv.Key, kv => kv.Value.CaloriasObjetivo);

    public async Task<ResultadoServicio<EvaluacionReadDto>> CrearAsync(EvaluacionInputDto dto, string? usuario, int usuarioId)
    {
        var perfil = await _unitOfWork.Evaluaciones.ObtenerPerfilAsync(dto.PerfilEstudianteId, tracking: true);
        if (perfil is null) return ResultadoServicio<EvaluacionReadDto>.Invalido(nameof(dto.PerfilEstudianteId), "El estudiante no existe.");

        var evaluacion = new EvaluacionNutricional
        {
            PerfilEstudianteId = perfil.Id,
            FechaRegistro = DateTime.Now,
            RegistradoPor = usuario
        };
        Aplicar(evaluacion, dto, perfil);
        await _unitOfWork.Evaluaciones.AgregarAsync(evaluacion);
        if (evaluacion.Estado == "Confirmado" && dto.ActualizarFicha) ActualizarFichaEquipo2(perfil, evaluacion, usuarioId);
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Evaluación {Estado} de {Estudiante}: {Dx} por {Usuario}",
            evaluacion.Estado, perfil.NombreCompleto, evaluacion.EstadoNutricional, usuario);
        return ResultadoServicio<EvaluacionReadDto>.Ok((await ObtenerAsync(evaluacion.Id))!,
            evaluacion.Estado == "Confirmado" ? "Diagnóstico confirmado." : "Borrador guardado.");
    }

    public async Task<ResultadoServicio<EvaluacionReadDto>> ActualizarAsync(int id, EvaluacionInputDto dto, string? usuario, int usuarioId)
    {
        var evaluacion = await _unitOfWork.Evaluaciones.ObtenerConEstudianteAsync(id, tracking: true);
        if (evaluacion is null) return ResultadoServicio<EvaluacionReadDto>.NoEncontrado("Evaluación no encontrada.");
        if (evaluacion.Estado == "Confirmado")
            return ResultadoServicio<EvaluacionReadDto>.Conflicto("Una evaluación confirmada no se puede modificar. Registra una nueva evaluación.");
        if (evaluacion.PerfilEstudianteId != dto.PerfilEstudianteId)
            return ResultadoServicio<EvaluacionReadDto>.Invalido(nameof(dto.PerfilEstudianteId), "No se puede cambiar el estudiante de una evaluación.");

        var perfil = evaluacion.PerfilEstudiante!;
        Aplicar(evaluacion, dto, perfil);
        if (evaluacion.Estado == "Confirmado" && dto.ActualizarFicha) ActualizarFichaEquipo2(perfil, evaluacion, usuarioId);
        await _unitOfWork.CompletarAsync();

        _logger.LogInformation("[EQUIPO 3] Evaluación {Id} actualizada ({Estado}) por {Usuario}", id, evaluacion.Estado, usuario);
        return ResultadoServicio<EvaluacionReadDto>.Ok((await ObtenerAsync(id))!,
            evaluacion.Estado == "Confirmado" ? "Diagnóstico confirmado." : "Borrador actualizado.");
    }

    public async Task<ResultadoServicio<bool>> EliminarAsync(int id, string? usuario)
    {
        var evaluacion = await _unitOfWork.Evaluaciones.ObtenerPorIdAsync(id);
        if (evaluacion is null) return ResultadoServicio<bool>.NoEncontrado("Evaluación no encontrada.");
        if (evaluacion.Estado == "Confirmado")
            return ResultadoServicio<bool>.Conflicto("Una evaluación confirmada forma parte del historial y no se puede eliminar.");

        _unitOfWork.Evaluaciones.Eliminar(evaluacion);
        await _unitOfWork.CompletarAsync();
        _logger.LogWarning("[EQUIPO 3] Borrador de evaluación {Id} eliminado por {Usuario}", id, usuario);
        return ResultadoServicio<bool>.Ok(true, "Borrador eliminado.");
    }

    public Task<PerfilEstudiante?> ObtenerPerfilAsync(int perfilId) => _unitOfWork.Evaluaciones.ObtenerPerfilAsync(perfilId);
    public Task<PerfilEstudiante?> ObtenerPerfilPorUsuarioAsync(int usuarioId) => _unitOfWork.Evaluaciones.ObtenerPerfilPorUsuarioAsync(usuarioId);

    // ------------------------------------------------------------------

    /// <summary>Copia el formulario y los resultados calculados a la entidad (también la usa la semilla de datos).</summary>
    internal static void Aplicar(EvaluacionNutricional e, EvaluacionInputDto dto, PerfilEstudiante perfil)
    {
        var calculo = Calcular(dto, perfil);

        e.Fecha = (dto.Fecha ?? DateTime.Today).Date;
        e.PesoKg = Math.Round(dto.PesoKg!.Value, 1);
        e.TallaCm = Math.Round(dto.TallaCm!.Value, 1);
        e.CinturaCm = dto.CinturaCm;
        e.NivelActividad = dto.NivelActividad;
        e.ComidasPorDia = dto.ComidasPorDia;
        e.FrecuenciaDesayuno = dto.FrecuenciaDesayuno;
        e.PorcionesFrutasDia = dto.PorcionesFrutasDia;
        e.PorcionesVerdurasDia = dto.PorcionesVerdurasDia;
        e.VasosAguaDia = dto.VasosAguaDia;
        e.BebidasAzucaradasSemana = dto.BebidasAzucaradasSemana;
        e.ComidaRapidaSemana = dto.ComidaRapidaSemana;
        e.MinutosActividadDia = dto.MinutosActividadDia;
        e.HorasSuenoDia = dto.HorasSuenoDia;
        e.HorasPantallaDia = dto.HorasPantallaDia;
        e.AlergiasRestricciones = Limpiar(dto.AlergiasRestricciones);
        e.ObservacionesHabitos = Limpiar(dto.ObservacionesHabitos);

        e.Imc = calculo.Imc;
        e.EdadMeses = calculo.EdadMeses;
        e.ZScoreImc = calculo.ZScoreImc;
        e.EstadoNutricional = calculo.EstadoNutricional;
        e.PuntajeHabitos = calculo.PuntajeHabitos;
        e.ObjetivoNutricional = string.IsNullOrWhiteSpace(dto.ObjetivoNutricional) ? calculo.ObjetivoSugerido : dto.ObjetivoNutricional;
        e.CaloriasObjetivo = dto.CaloriasObjetivo ?? calculo.CaloriasSugeridas;
        e.Diagnostico = Limpiar(dto.Diagnostico) ?? calculo.DiagnosticoSugerido;
        e.Indicaciones = Limpiar(dto.Indicaciones) ?? Limpiar(calculo.IndicacionesSugeridas);

        if (dto.Confirmar)
        {
            e.Estado = "Confirmado";
            e.FechaConfirmacion = DateTime.Now;
        }
        else
        {
            e.Estado = "Borrador";
        }
    }

    /// <summary>
    /// Integración con el Equipo 2: el peso y la talla medidos por el nutricionista se guardan en la ficha del
    /// estudiante y como nueva medición de su historial (misma regla de clasificación que usa ese módulo).
    /// </summary>
    private void ActualizarFichaEquipo2(PerfilEstudiante perfil, EvaluacionNutricional e, int usuarioId)
    {
        var cambio = Math.Abs(perfil.PesoKg - e.PesoKg) > 0.001 || Math.Abs(perfil.TallaCm - e.TallaCm) > 0.001;
        perfil.PesoKg = e.PesoKg;
        perfil.TallaCm = e.TallaCm;
        perfil.FechaActualizacion = DateTime.Now;
        if (!cambio) return;

        var imc = CalculosNutricionales.CalcularImc(e.PesoKg, e.TallaCm);
        _unitOfWork.Evaluaciones.AgregarMedicion(new MedicionAntropometrica
        {
            PerfilEstudianteId = perfil.Id,
            FechaMedicion = DateTime.Now,
            PesoKg = e.PesoKg,
            TallaCm = e.TallaCm,
            Imc = imc,
            Clasificacion = CalculosNutricionales.Clasificar(imc),
            Nota = "Evaluación nutricional (Nutricionista - Equipo 3)",
            RegistradoPorId = usuarioId
        });
    }

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static EvaluacionReadDto ToReadDto(EvaluacionNutricional e)
    {
        var perfil = e.PerfilEstudiante!;
        var input = new EvaluacionInputDto
        {
            PerfilEstudianteId = e.PerfilEstudianteId, Fecha = e.Fecha, PesoKg = e.PesoKg, TallaCm = e.TallaCm,
            NivelActividad = e.NivelActividad, ComidasPorDia = e.ComidasPorDia, FrecuenciaDesayuno = e.FrecuenciaDesayuno,
            PorcionesFrutasDia = e.PorcionesFrutasDia, PorcionesVerdurasDia = e.PorcionesVerdurasDia, VasosAguaDia = e.VasosAguaDia,
            BebidasAzucaradasSemana = e.BebidasAzucaradasSemana, ComidaRapidaSemana = e.ComidaRapidaSemana,
            MinutosActividadDia = e.MinutosActividadDia, HorasSuenoDia = e.HorasSuenoDia, HorasPantallaDia = e.HorasPantallaDia,
            ObjetivoNutricional = e.ObjetivoNutricional, CaloriasObjetivo = e.CaloriasObjetivo
        };
        var calculo = Calcular(input, perfil);

        return new EvaluacionReadDto
        {
            Id = e.Id,
            PerfilEstudianteId = e.PerfilEstudianteId,
            EstudianteNombre = perfil.NombreCompleto,
            Curso = perfil.Curso,
            Sexo = perfil.Sexo,
            Fecha = e.Fecha,
            PesoKg = e.PesoKg,
            TallaCm = e.TallaCm,
            CinturaCm = e.CinturaCm,
            NivelActividad = e.NivelActividad,
            ComidasPorDia = e.ComidasPorDia,
            FrecuenciaDesayuno = e.FrecuenciaDesayuno,
            PorcionesFrutasDia = e.PorcionesFrutasDia,
            PorcionesVerdurasDia = e.PorcionesVerdurasDia,
            VasosAguaDia = e.VasosAguaDia,
            BebidasAzucaradasSemana = e.BebidasAzucaradasSemana,
            ComidaRapidaSemana = e.ComidaRapidaSemana,
            MinutosActividadDia = e.MinutosActividadDia,
            HorasSuenoDia = e.HorasSuenoDia,
            HorasPantallaDia = e.HorasPantallaDia,
            AlergiasRestricciones = e.AlergiasRestricciones,
            ObservacionesHabitos = e.ObservacionesHabitos,
            ObjetivoNutricional = e.ObjetivoNutricional,
            CaloriasObjetivo = e.CaloriasObjetivo,
            Diagnostico = e.Diagnostico,
            Indicaciones = e.Indicaciones,
            Estado = e.Estado,
            FechaRegistro = e.FechaRegistro,
            FechaConfirmacion = e.FechaConfirmacion,
            RegistradoPor = e.RegistradoPor,
            // Los valores guardados mandan (por si cambió la ficha después): se copian sobre el cálculo.
            Calculo = new EvaluacionCalculoDto
            {
                Imc = e.Imc,
                EdadMeses = e.EdadMeses,
                ZScoreImc = e.ZScoreImc,
                EstadoNutricional = e.EstadoNutricional,
                Referencia = calculo.Referencia,
                Habitos = calculo.Habitos,
                PuntajeHabitos = e.PuntajeHabitos,
                CaloriasSugeridas = calculo.CaloriasSugeridas,
                ObjetivoSugerido = calculo.ObjetivoSugerido,
                DiagnosticoSugerido = calculo.DiagnosticoSugerido,
                IndicacionesSugeridas = calculo.IndicacionesSugeridas,
                CaloriasPorComida = calculo.CaloriasPorComida
            }
        };
    }
}
