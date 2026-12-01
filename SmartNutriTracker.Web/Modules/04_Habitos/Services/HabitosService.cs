using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Services;

/// <summary>Quién hace la operación (para permisos y auditoría del registro).</summary>
public record Actor(int UsuarioId, string Rol, string Nombre)
{
    public bool EsPersonalDeSalud => Rol is "Nutricionista" or "Médico" or "Admin";
}

public interface IHabitosService
{
    Task<int?> PerfilDeUsuarioAsync(int usuarioId);
    Task<ResultadoServicio<DiaHabitosDto>> ObtenerDiaAsync(int perfilId, DateTime fecha, Actor actor);
    Task<ResultadoServicio<DiaHabitosDto>> GuardarHabitosAsync(int perfilId, DateTime fecha, HabitosDiaInputDto input, Actor actor);
    Task<ResultadoServicio<DiaHabitosDto>> AgregarConsumoAsync(int perfilId, DateTime fecha, ConsumoInputDto input, Actor actor);
    Task<ResultadoServicio<DiaHabitosDto>> EliminarConsumoAsync(int perfilId, int consumoId, Actor actor);
    Task<ResultadoServicio<DiaHabitosDto>> CopiarMenuAsignadoAsync(int perfilId, DateTime fecha, string tipoComida, Actor actor);
    Task<ResultadoServicio<HistorialHabitosDto>> HistorialAsync(int perfilId, int dias, DateTime? hasta = null);
    Task<ResultadoServicio<MetasDto>> GuardarMetasAsync(int perfilId, MetasInputDto input, Actor actor);
    Task<ResultadoServicio<MetasDto>> RestablecerMetasAsync(int perfilId);
    Task<List<EstudianteHabitosDto>> ListarEstudiantesAsync(string? buscar);
}

/// <summary>HU-19 a HU-22: registro diario de hábitos y consumo real, historial y metas.</summary>
public class HabitosService : IHabitosService
{
    private readonly AppDbContext _db;
    private readonly Func<DateTime> _hoy;

    public HabitosService(AppDbContext db) : this(db, () => DateTime.Today) { }

    /// <summary>Constructor para pruebas: permite fijar "hoy".</summary>
    public HabitosService(AppDbContext db, Func<DateTime> hoy)
    {
        _db = db;
        _hoy = hoy;
    }

    public async Task<int?> PerfilDeUsuarioAsync(int usuarioId) =>
        await _db.PerfilesEstudiantes.Where(p => p.UsuarioId == usuarioId).Select(p => (int?)p.Id).FirstOrDefaultAsync();

    // ------------------------------------------------------------------ Día (HU-19, HU-20, HU-22)

    public async Task<ResultadoServicio<DiaHabitosDto>> ObtenerDiaAsync(int perfilId, DateTime fecha, Actor actor)
    {
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<DiaHabitosDto>.NoEncontrado("El estudiante no existe.");

        var dia = fecha.Date;
        var registro = await _db.RegistrosHabitos.AsNoTracking()
            .Include(r => r.Consumos).ThenInclude(c => c.Alimento)
            .FirstOrDefaultAsync(r => r.PerfilEstudianteId == perfilId && r.Fecha == dia);
        var metas = await MetasAsync(perfilId, perfil.Edad);
        var (editable, motivo) = HabitosCalculadora.PuedeEditar(dia, _hoy(), actor.EsPersonalDeSalud);

        var cumplimiento = HabitosCalculadora.EvaluarMetas(registro, metas.Entidad);
        var consumos = (registro?.Consumos ?? new List<ConsumoAlimento>())
            .Where(c => c.Alimento != null)
            .OrderBy(c => Array.IndexOf(HabitosCalculadora.Comidas, c.TipoComida)).ThenBy(c => c.Id)
            .Select(ALeer).ToList();

        var objetivo = await _db.EvaluacionesNutricionales.AsNoTracking()
            .Where(e => e.PerfilEstudianteId == perfilId && e.Estado == "Confirmado")
            .OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).Select(e => (double?)e.CaloriasObjetivo).FirstOrDefaultAsync();

        var tiposConMenu = await _db.MenusDiarios.AsNoTracking()
            .Where(m => m.PerfilEstudianteId == perfilId && m.Fecha.Date == dia && m.Detalles.Any())
            .Select(m => m.TipoComida).Distinct().ToListAsync();

        var dto = new DiaHabitosDto
        {
            PerfilEstudianteId = perfilId,
            Estudiante = perfil.NombreCompleto,
            Fecha = dia,
            Existe = registro != null,
            Editable = editable,
            MotivoNoEditable = motivo,
            Habitos = registro == null ? new HabitosDiaInputDto() : AInput(registro),
            RegistradoPor = registro?.RegistradoPor,
            FechaActualizacion = registro?.FechaActualizacion ?? registro?.FechaCreacion,
            Metas = metas.Dto,
            Cumplimiento = cumplimiento,
            Puntaje = HabitosCalculadora.Puntaje(cumplimiento),
            Consumos = consumos,
            PorComida = consumos.GroupBy(c => c.TipoComida)
                .Select(g => new TotalesComidaDto(g.Key, Math.Round(g.Sum(x => x.Calorias)), g.Count())).ToList(),
            CaloriasConsumidas = Math.Round(consumos.Sum(c => c.Calorias)),
            ProteinasConsumidas = Math.Round(consumos.Sum(c => c.Proteinas), 1),
            CarbohidratosConsumidos = Math.Round(consumos.Sum(c => c.Carbohidratos), 1),
            GrasasConsumidas = Math.Round(consumos.Sum(c => c.Grasas), 1),
            CaloriasObjetivo = objetivo is > 0 ? objetivo : null,
            MenusDisponibles = HabitosCalculadora.Comidas.Where(tiposConMenu.Contains).ToList()
        };
        return ResultadoServicio<DiaHabitosDto>.Ok(dto);
    }

    public async Task<ResultadoServicio<DiaHabitosDto>> GuardarHabitosAsync(int perfilId, DateTime fecha, HabitosDiaInputDto input, Actor actor)
    {
        var errores = Validar(input);
        if (errores != null) return errores;

        var (registro, error) = await ObtenerParaEditarAsync(perfilId, fecha, actor, crear: true);
        if (error != null) return error;

        registro!.HorasSueno = input.HorasSueno;
        registro.VasosAgua = input.VasosAgua;
        registro.MinutosActividad = input.MinutosActividad;
        registro.TipoActividad = string.IsNullOrWhiteSpace(input.TipoActividad) ? null : input.TipoActividad.Trim();
        registro.PorcionesFrutasVerduras = input.PorcionesFrutasVerduras;
        registro.Desayuno = input.Desayuno;
        registro.HorasPantalla = input.HorasPantalla;
        registro.BebidasAzucaradas = input.BebidasAzucaradas;
        registro.ComidaRapida = input.ComidaRapida;
        registro.Notas = string.IsNullOrWhiteSpace(input.Notas) ? null : input.Notas.Trim();
        Firmar(registro, actor);
        await _db.SaveChangesAsync();
        return await ObtenerDiaAsync(perfilId, fecha, actor);
    }

    public async Task<ResultadoServicio<DiaHabitosDto>> AgregarConsumoAsync(int perfilId, DateTime fecha, ConsumoInputDto input, Actor actor)
    {
        var tipo = HabitosCalculadora.Normalizar(input.TipoComida);
        if (tipo.Length == 0) return ResultadoServicio<DiaHabitosDto>.Invalido(nameof(input.TipoComida), "La comida debe ser Desayuno, Almuerzo, Merienda, Cena o Snack.");
        if (input.Cantidad is <= 0 or > 5000) return ResultadoServicio<DiaHabitosDto>.Invalido(nameof(input.Cantidad), "La cantidad debe ser mayor que 0.");

        var alimento = await _db.Alimentos.AsNoTracking().FirstOrDefaultAsync(a => a.Id == input.AlimentoId);
        if (alimento == null) return ResultadoServicio<DiaHabitosDto>.Invalido(nameof(input.AlimentoId), "El alimento no existe en el catálogo.");

        var unidad = Alimentos.Models.Catalogos.NormalizarUnidad(string.IsNullOrWhiteSpace(input.Unidad) ? alimento.UnidadPorcion : input.Unidad);
        if (unidad == null) return ResultadoServicio<DiaHabitosDto>.Invalido(nameof(input.Unidad), "La unidad debe ser g, ml o unid.");

        var (registro, error) = await ObtenerParaEditarAsync(perfilId, fecha, actor, crear: true);
        if (error != null) return error;

        registro!.Consumos.Add(new ConsumoAlimento
        {
            AlimentoId = alimento.Id,
            TipoComida = tipo,
            Cantidad = input.Cantidad,
            Unidad = unidad,
            Gramos = Math.Round(NutricionCalculadora.ConvertirAGramos(alimento, input.Cantidad, unidad), 1)
        });
        Firmar(registro, actor);
        await _db.SaveChangesAsync();
        return await ObtenerDiaAsync(perfilId, fecha, actor);
    }

    public async Task<ResultadoServicio<DiaHabitosDto>> EliminarConsumoAsync(int perfilId, int consumoId, Actor actor)
    {
        var consumo = await _db.ConsumosAlimentos.Include(c => c.Registro)
            .FirstOrDefaultAsync(c => c.Id == consumoId && c.Registro!.PerfilEstudianteId == perfilId);
        if (consumo == null) return ResultadoServicio<DiaHabitosDto>.NoEncontrado("Ese alimento no está en el registro.");

        var (puede, motivo) = HabitosCalculadora.PuedeEditar(consumo.Registro!.Fecha, _hoy(), actor.EsPersonalDeSalud);
        if (!puede) return ResultadoServicio<DiaHabitosDto>.Invalido("Fecha", motivo!);

        var fecha = consumo.Registro.Fecha;
        Firmar(consumo.Registro, actor);
        _db.ConsumosAlimentos.Remove(consumo);
        await _db.SaveChangesAsync();
        return await ObtenerDiaAsync(perfilId, fecha, actor);
    }

    /// <summary>HU-19: "comí lo del menú": copia los alimentos del menú asignado para esa comida.</summary>
    public async Task<ResultadoServicio<DiaHabitosDto>> CopiarMenuAsignadoAsync(int perfilId, DateTime fecha, string tipoComida, Actor actor)
    {
        var tipo = HabitosCalculadora.Normalizar(tipoComida);
        var dia = fecha.Date;
        var menu = await _db.MenusDiarios.AsNoTracking().Include(m => m.Detalles)
            .Where(m => m.PerfilEstudianteId == perfilId && m.Fecha.Date == dia && m.TipoComida == tipo)
            .OrderByDescending(m => m.FechaCreacion).FirstOrDefaultAsync();
        if (menu == null || menu.Detalles.Count == 0)
            return ResultadoServicio<DiaHabitosDto>.NoEncontrado($"No tienes un menú asignado de {tipo} para ese día.");

        var (registro, error) = await ObtenerParaEditarAsync(perfilId, fecha, actor, crear: true);
        if (error != null) return error;

        // Si ya se había copiado ese menú, se reemplaza (no se duplica).
        registro!.Consumos.RemoveAll(c => c.TipoComida == tipo && c.DelMenuAsignado);
        foreach (var d in menu.Detalles.OrderBy(d => d.Orden))
        {
            registro.Consumos.Add(new ConsumoAlimento
            {
                AlimentoId = d.AlimentoId, TipoComida = tipo, Cantidad = d.Cantidad, Unidad = d.Unidad,
                Gramos = d.Gramos, DelMenuAsignado = true
            });
        }
        Firmar(registro, actor);
        await _db.SaveChangesAsync();
        return await ObtenerDiaAsync(perfilId, fecha, actor);
    }

    // ------------------------------------------------------------------ Historial (HU-21)

    public async Task<ResultadoServicio<HistorialHabitosDto>> HistorialAsync(int perfilId, int dias, DateTime? hasta = null)
    {
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<HistorialHabitosDto>.NoEncontrado("El estudiante no existe.");

        dias = Math.Clamp(dias, 7, 90);
        var fin = (hasta ?? _hoy()).Date;
        // Se traen 14 días extra para comparar la última semana con la anterior.
        var desde = fin.AddDays(-Math.Max(dias, 14) + 1);
        var registros = await _db.RegistrosHabitos.AsNoTracking()
            .Include(r => r.Consumos).ThenInclude(c => c.Alimento)
            .Where(r => r.PerfilEstudianteId == perfilId && r.Fecha >= desde && r.Fecha <= fin)
            .ToListAsync();
        var metas = await MetasAsync(perfilId, perfil.Edad);
        var porFecha = registros.ToDictionary(r => r.Fecha.Date);

        List<DiaHistorialDto> Filas(DateTime a, DateTime b)
        {
            var lista = new List<DiaHistorialDto>();
            for (var d = b; d >= a; d = d.AddDays(-1))
            {
                porFecha.TryGetValue(d, out var r);
                var cumpl = HabitosCalculadora.EvaluarMetas(r, metas.Entidad);
                lista.Add(new DiaHistorialDto
                {
                    Fecha = d,
                    Registrado = r != null,
                    HorasSueno = r?.HorasSueno,
                    VasosAgua = r?.VasosAgua,
                    MinutosActividad = r?.MinutosActividad,
                    PorcionesFrutasVerduras = r?.PorcionesFrutasVerduras,
                    HorasPantalla = r?.HorasPantalla,
                    Desayuno = r?.Desayuno,
                    Calorias = Math.Round(r?.Consumos.Where(c => c.Alimento != null).Sum(c => c.Alimento!.Calorias * c.Gramos / 100.0) ?? 0),
                    Puntaje = HabitosCalculadora.Puntaje(cumpl),
                    MetasCumplidas = cumpl.Count(x => x.Cumplida == true),
                    MetasEvaluadas = cumpl.Count(x => x.Cumplida != null)
                });
            }
            return lista;
        }

        var filas = Filas(fin.AddDays(-dias + 1), fin);
        var semana = Filas(fin.AddDays(-6), fin);
        var anterior = Filas(fin.AddDays(-13), fin.AddDays(-7));

        static double? Prom<T>(IEnumerable<DiaHistorialDto> f, Func<DiaHistorialDto, T?> sel) where T : struct, IConvertible
        {
            var v = f.Select(sel).Where(x => x.HasValue).Select(x => Convert.ToDouble(x!.Value)).ToList();
            return v.Count == 0 ? null : Math.Round(v.Average(), 1);
        }

        TendenciaDto T(string nombre, string icono, Func<DiaHistorialDto, double?> sel, string unidad, bool masEsMejor, double umbral)
        {
            var a = Prom(semana, sel);
            var b = Prom(anterior, sel);
            return new TendenciaDto(nombre, icono, a, b, unidad, HabitosCalculadora.Tendencia(a, b, masEsMejor, umbral), masEsMejor);
        }

        var dto = new HistorialHabitosDto
        {
            PerfilEstudianteId = perfilId,
            Estudiante = perfil.NombreCompleto,
            Curso = perfil.Curso,
            Dias = dias,
            Registros = filas,
            Metas = metas.Dto,
            DiasRegistrados = filas.Count(f => f.Registrado),
            PuntajePromedio = Prom(semana, f => (double?)f.Puntaje),
            RachaActual = HabitosCalculadora.Racha(registros.Select(r => r.Fecha), fin),
            Tendencias = new List<TendenciaDto>
            {
                T("Puntaje del día", "⭐", f => f.Puntaje, "pts", true, 5),
                T("Agua", "💧", f => f.VasosAgua, "vasos", true, 1),
                T("Sueño", "😴", f => f.HorasSueno, "h", true, 0.5),
                T("Actividad física", "🏃", f => f.MinutosActividad, "min", true, 10),
                T("Frutas y verduras", "🥦", f => f.PorcionesFrutasVerduras, "porc.", true, 1),
                T("Pantallas", "📱", f => f.HorasPantalla, "h", false, 0.5)
            }
        };
        dto.TendenciaGeneral = dto.Tendencias[0].Estado;
        return ResultadoServicio<HistorialHabitosDto>.Ok(dto);
    }

    // ------------------------------------------------------------------ Metas (las asigna el nutricionista)

    public async Task<ResultadoServicio<MetasDto>> GuardarMetasAsync(int perfilId, MetasInputDto input, Actor actor)
    {
        if (!actor.EsPersonalDeSalud) return ResultadoServicio<MetasDto>.Invalido("Rol", "Solo el nutricionista o el médico pueden asignar metas.");
        var contexto = new ValidationContext(input);
        var resultados = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, contexto, resultados, true))
        {
            var r = resultados[0];
            return ResultadoServicio<MetasDto>.Invalido(r.MemberNames.FirstOrDefault() ?? "Metas", r.ErrorMessage!);
        }
        if (!await _db.PerfilesEstudiantes.AnyAsync(p => p.Id == perfilId))
            return ResultadoServicio<MetasDto>.NoEncontrado("El estudiante no existe.");

        var meta = await _db.MetasHabitos.FindAsync(perfilId);
        if (meta == null)
        {
            meta = new MetaHabitos { PerfilEstudianteId = perfilId };
            _db.MetasHabitos.Add(meta);
        }
        meta.HorasSuenoMin = input.HorasSuenoMin;
        meta.VasosAguaMin = input.VasosAguaMin;
        meta.MinutosActividadMin = input.MinutosActividadMin;
        meta.PorcionesFrutasVerdurasMin = input.PorcionesFrutasVerdurasMin;
        meta.HorasPantallaMax = input.HorasPantallaMax;
        meta.BebidasAzucaradasMax = input.BebidasAzucaradasMax;
        meta.Indicaciones = string.IsNullOrWhiteSpace(input.Indicaciones) ? null : input.Indicaciones.Trim();
        meta.AsignadoPor = actor.Nombre;
        meta.FechaActualizacion = DateTime.Now;
        await _db.SaveChangesAsync();
        return ResultadoServicio<MetasDto>.Ok(AMetasDto(meta, true), "Metas guardadas.");
    }

    public async Task<ResultadoServicio<MetasDto>> RestablecerMetasAsync(int perfilId)
    {
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<MetasDto>.NoEncontrado("El estudiante no existe.");
        var meta = await _db.MetasHabitos.FindAsync(perfilId);
        if (meta != null)
        {
            _db.MetasHabitos.Remove(meta);
            await _db.SaveChangesAsync();
        }
        return ResultadoServicio<MetasDto>.Ok(AMetasDto(HabitosCalculadora.MetasPorDefecto(perfil.Edad), false), "Se usan las metas recomendadas para su edad.");
    }

    // ------------------------------------------------------------------ Lista para el nutricionista

    public async Task<List<EstudianteHabitosDto>> ListarEstudiantesAsync(string? buscar)
    {
        var hoy = _hoy();
        var desde = hoy.AddDays(-13);
        var perfiles = await _db.PerfilesEstudiantes.AsNoTracking().OrderBy(p => p.Curso).ThenBy(p => p.NombreCompleto).ToListAsync();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim().ToLowerInvariant();
            perfiles = perfiles.Where(p => p.NombreCompleto.ToLowerInvariant().Contains(t) || p.Curso.ToLowerInvariant().Contains(t)).ToList();
        }
        var ids = perfiles.Select(p => p.Id).ToList();
        var registros = await _db.RegistrosHabitos.AsNoTracking()
            .Where(r => ids.Contains(r.PerfilEstudianteId) && r.Fecha >= desde && r.Fecha <= hoy).ToListAsync();
        var ultimos = await _db.RegistrosHabitos.AsNoTracking().Where(r => ids.Contains(r.PerfilEstudianteId))
            .GroupBy(r => r.PerfilEstudianteId).Select(g => new { g.Key, Ultimo = g.Max(r => r.Fecha) }).ToDictionaryAsync(x => x.Key, x => x.Ultimo);
        var metas = await _db.MetasHabitos.AsNoTracking().Where(m => ids.Contains(m.PerfilEstudianteId)).ToDictionaryAsync(m => m.PerfilEstudianteId);

        return perfiles.Select(p =>
        {
            var meta = metas.TryGetValue(p.Id, out var m) ? m : HabitosCalculadora.MetasPorDefecto(p.Edad);
            double? Prom(DateTime a, DateTime b)
            {
                var v = registros.Where(r => r.PerfilEstudianteId == p.Id && r.Fecha >= a && r.Fecha <= b)
                    .Select(r => HabitosCalculadora.Puntaje(HabitosCalculadora.EvaluarMetas(r, meta))).Where(x => x.HasValue).Select(x => (double)x!.Value).ToList();
                return v.Count == 0 ? null : Math.Round(v.Average(), 1);
            }
            var actual = Prom(hoy.AddDays(-6), hoy);
            return new EstudianteHabitosDto
            {
                PerfilEstudianteId = p.Id,
                Nombre = p.NombreCompleto,
                Curso = p.Curso,
                UsuarioId = p.UsuarioId,
                UltimoRegistro = ultimos.TryGetValue(p.Id, out var u) ? u : null,
                DiasRegistrados7 = registros.Count(r => r.PerfilEstudianteId == p.Id && r.Fecha >= hoy.AddDays(-6)),
                PuntajePromedio7 = actual,
                Tendencia = HabitosCalculadora.Tendencia(actual, Prom(hoy.AddDays(-13), hoy.AddDays(-7))),
                MetasPersonalizadas = metas.ContainsKey(p.Id)
            };
        }).ToList();
    }

    // ------------------------------------------------------------------ Ayudantes

    private async Task<(RegistroHabito? Registro, ResultadoServicio<DiaHabitosDto>? Error)> ObtenerParaEditarAsync(
        int perfilId, DateTime fecha, Actor actor, bool crear)
    {
        var dia = fecha.Date;
        var (puede, motivo) = HabitosCalculadora.PuedeEditar(dia, _hoy(), actor.EsPersonalDeSalud);
        if (!puede) return (null, ResultadoServicio<DiaHabitosDto>.Invalido("Fecha", motivo!));
        if (!await _db.PerfilesEstudiantes.AnyAsync(p => p.Id == perfilId))
            return (null, ResultadoServicio<DiaHabitosDto>.NoEncontrado("El estudiante no existe."));

        var registro = await _db.RegistrosHabitos.Include(r => r.Consumos)
            .FirstOrDefaultAsync(r => r.PerfilEstudianteId == perfilId && r.Fecha == dia);
        if (registro == null && crear)
        {
            registro = new RegistroHabito { PerfilEstudianteId = perfilId, Fecha = dia, FechaCreacion = DateTime.Now };
            _db.RegistrosHabitos.Add(registro);
        }
        return (registro, null);
    }

    private static void Firmar(RegistroHabito r, Actor actor)
    {
        r.RegistradoPor = actor.Rol;
        r.RegistradoPorUsuarioId = actor.UsuarioId;
        if (r.Id != 0) r.FechaActualizacion = DateTime.Now;
    }

    private static ResultadoServicio<DiaHabitosDto>? Validar(HabitosDiaInputDto input)
    {
        var resultados = new List<ValidationResult>();
        if (Validator.TryValidateObject(input, new ValidationContext(input), resultados, true)) return null;
        var r = resultados[0];
        return ResultadoServicio<DiaHabitosDto>.Invalido(r.MemberNames.FirstOrDefault() ?? "Habitos", r.ErrorMessage!);
    }

    private async Task<(MetaHabitos Entidad, MetasDto Dto)> MetasAsync(int perfilId, int edad)
    {
        var meta = await _db.MetasHabitos.AsNoTracking().FirstOrDefaultAsync(m => m.PerfilEstudianteId == perfilId);
        var entidad = meta ?? HabitosCalculadora.MetasPorDefecto(edad);
        return (entidad, AMetasDto(entidad, meta != null));
    }

    private static MetasDto AMetasDto(MetaHabitos m, bool personalizadas) => new()
    {
        HorasSuenoMin = m.HorasSuenoMin,
        VasosAguaMin = m.VasosAguaMin,
        MinutosActividadMin = m.MinutosActividadMin,
        PorcionesFrutasVerdurasMin = m.PorcionesFrutasVerdurasMin,
        HorasPantallaMax = m.HorasPantallaMax,
        BebidasAzucaradasMax = m.BebidasAzucaradasMax,
        Indicaciones = m.Indicaciones,
        Personalizadas = personalizadas,
        AsignadoPor = personalizadas ? m.AsignadoPor : null,
        FechaActualizacion = personalizadas ? m.FechaActualizacion : null
    };

    private static HabitosDiaInputDto AInput(RegistroHabito r) => new()
    {
        HorasSueno = r.HorasSueno, VasosAgua = r.VasosAgua, MinutosActividad = r.MinutosActividad, TipoActividad = r.TipoActividad,
        PorcionesFrutasVerduras = r.PorcionesFrutasVerduras, Desayuno = r.Desayuno, HorasPantalla = r.HorasPantalla,
        BebidasAzucaradas = r.BebidasAzucaradas, ComidaRapida = r.ComidaRapida, Notas = r.Notas
    };

    private static ConsumoReadDto ALeer(ConsumoAlimento c)
    {
        var a = c.Alimento!;
        var f = c.Gramos / 100.0;
        return new ConsumoReadDto(c.Id, a.Id, a.Nombre, a.Icono, c.TipoComida, c.Cantidad, c.Unidad, c.Gramos,
            Math.Round(a.Calorias * f, 1), Math.Round(a.Proteinas * f, 1), Math.Round(a.Carbohidratos * f, 1), Math.Round(a.Grasas * f, 1), c.DelMenuAsignado);
    }
}
