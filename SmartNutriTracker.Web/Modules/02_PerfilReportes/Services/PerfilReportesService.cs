using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.DTOs;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Services;

/// <summary>
/// Lógica de negocio del Módulo 02 (HU-08 a HU-12). Se instancia con el AppDbContext
/// (no requiere registro en Program.cs, que pertenece al núcleo).
/// </summary>
public class PerfilReportesService
{
    private const int DiasMedicionDesactualizada = 30;
    private const double VariacionBruscaKg = 1.5;

    private readonly AppDbContext _db;

    public PerfilReportesService(AppDbContext db)
    {
        _db = db;
    }

    // ========================================================================
    // HU-08: Registro de estudiantes
    // ========================================================================
    public async Task<(PerfilEstudiante? Perfil, string? Error)> RegistrarEstudianteAsync(
        RegistroEstudianteInput input, int registradoPorId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);

        var errorMedidas = ValidarMedidas(input.PesoKg, input.TallaCm);
        if (errorMedidas != null) return (null, errorMedidas);

        if (input.FechaNacimiento is null)
            return (null, "La fecha de nacimiento es obligatoria.");

        var nacimiento = input.FechaNacimiento.Value.Date;
        var edad = CalculosNutricionales.CalcularEdad(nacimiento);
        if (edad < 3 || edad > 25)
            return (null, "La fecha de nacimiento no corresponde a un estudiante escolar (3 a 25 años).");

        if (!CatalogosPerfil.Sexos.Contains(input.Sexo))
            return (null, "El sexo seleccionado no es válido.");

        if (!CatalogosPerfil.Objetivos.Contains(input.Objetivo))
            return (null, "El objetivo nutricional seleccionado no es válido.");

        int? usuarioId = null;
        Usuario? usuarioNuevo = null;
        var email = input.Email?.Trim().ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(email))
        {
            var existente = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
            if (existente != null)
            {
                if (existente.Rol != "Estudiante")
                    return (null, "Ese correo pertenece a una cuenta que no es de Estudiante.");

                if (await _db.PerfilesEstudiantes.AnyAsync(p => p.UsuarioId == existente.Id))
                    return (null, "Ese correo ya está vinculado a otro estudiante registrado.");

                usuarioId = existente.Id;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.PasswordTemporal) || input.PasswordTemporal.Length < 8)
                    return (null, "Para crear la cuenta de acceso ingresa una contraseña temporal de al menos 8 caracteres.");

                usuarioNuevo = new Usuario
                {
                    NombreCompleto = input.NombreCompleto.Trim(),
                    Email = email,
                    PasswordHash = DbInitializer.HashPassword(input.PasswordTemporal),
                    Rol = "Estudiante",
                    EquipoAsignado = "Estudiantes - Perfil y Reportes",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow
                };
            }
        }

        await using var transaccion = await _db.Database.BeginTransactionAsync();

        if (usuarioNuevo != null)
        {
            _db.Usuarios.Add(usuarioNuevo);
            await _db.SaveChangesAsync();
            usuarioId = usuarioNuevo.Id;
        }

        var ahora = DateTime.Now;
        var peso = input.PesoKg!.Value;
        var talla = input.TallaCm!.Value;
        var imc = CalculosNutricionales.CalcularImc(peso, talla);

        var perfil = new PerfilEstudiante
        {
            UsuarioId = usuarioId,
            NombreCompleto = input.NombreCompleto.Trim(),
            Documento = string.IsNullOrWhiteSpace(input.Documento) ? null : input.Documento.Trim(),
            Curso = input.Curso.Trim(),
            FechaNacimiento = nacimiento,
            Sexo = input.Sexo,
            PesoKg = peso,
            TallaCm = talla,
            Objetivo = input.Objetivo,
            Observaciones = string.IsNullOrWhiteSpace(input.Observaciones) ? null : input.Observaciones.Trim(),
            RegistradoPorId = registradoPorId,
            FechaRegistro = ahora,
            FechaActualizacion = ahora
        };

        perfil.Mediciones.Add(new MedicionAntropometrica
        {
            FechaMedicion = ahora,
            PesoKg = peso,
            TallaCm = talla,
            Imc = imc,
            Clasificacion = CalculosNutricionales.Clasificar(imc),
            Nota = "Medición inicial al registrar al estudiante",
            RegistradoPorId = registradoPorId
        });

        _db.PerfilesEstudiantes.Add(perfil);
        await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return (perfil, null);
    }

    // ========================================================================
    // HU-09: Ver perfil
    // ========================================================================
    public async Task<PerfilEstudiante?> ObtenerPerfilAsync(int perfilId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);
        return await _db.PerfilesEstudiantes
            .AsNoTracking()
            .Include(p => p.Mediciones)
            .FirstOrDefaultAsync(p => p.Id == perfilId);
    }

    public async Task<PerfilEstudiante?> ObtenerPerfilPorUsuarioAsync(int usuarioId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);
        return await _db.PerfilesEstudiantes
            .AsNoTracking()
            .Include(p => p.Mediciones)
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
    }

    // ========================================================================
    // HU-10: Editar perfil
    // ========================================================================
    public async Task<(PerfilEstudiante? Perfil, string? Error)> ActualizarPerfilAsync(
        int perfilId, EditarPerfilInput input, bool editaDatosPersonales, int actualizadoPorId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);

        var perfil = await _db.PerfilesEstudiantes.FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return (null, "No se encontró el perfil del estudiante.");

        var errorMedidas = ValidarMedidas(input.PesoKg, input.TallaCm);
        if (errorMedidas != null) return (null, errorMedidas);

        if (!CatalogosPerfil.Objetivos.Contains(input.Objetivo))
            return (null, "El objetivo nutricional seleccionado no es válido.");

        if (editaDatosPersonales)
        {
            if (string.IsNullOrWhiteSpace(input.NombreCompleto)) return (null, "El nombre completo es obligatorio.");
            if (string.IsNullOrWhiteSpace(input.Curso)) return (null, "El curso es obligatorio.");
            if (input.FechaNacimiento is null) return (null, "La fecha de nacimiento es obligatoria.");
            if (input.Sexo is null || !CatalogosPerfil.Sexos.Contains(input.Sexo)) return (null, "El sexo seleccionado no es válido.");

            var edad = CalculosNutricionales.CalcularEdad(input.FechaNacimiento.Value.Date);
            if (edad < 3 || edad > 25)
                return (null, "La fecha de nacimiento no corresponde a un estudiante escolar (3 a 25 años).");

            perfil.NombreCompleto = input.NombreCompleto.Trim();
            perfil.Documento = string.IsNullOrWhiteSpace(input.Documento) ? null : input.Documento.Trim();
            perfil.Curso = input.Curso.Trim();
            perfil.FechaNacimiento = input.FechaNacimiento.Value.Date;
            perfil.Sexo = input.Sexo;
            perfil.Observaciones = string.IsNullOrWhiteSpace(input.Observaciones) ? null : input.Observaciones.Trim();
        }

        var peso = input.PesoKg!.Value;
        var talla = input.TallaCm!.Value;
        var cambioMedidas = Math.Abs(perfil.PesoKg - peso) > 0.001 || Math.Abs(perfil.TallaCm - talla) > 0.001;

        perfil.PesoKg = peso;
        perfil.TallaCm = talla;
        perfil.Objetivo = input.Objetivo;
        perfil.FechaActualizacion = DateTime.Now;

        if (cambioMedidas)
        {
            var imc = CalculosNutricionales.CalcularImc(peso, talla);
            _db.MedicionesAntropometricas.Add(new MedicionAntropometrica
            {
                PerfilEstudianteId = perfil.Id,
                FechaMedicion = DateTime.Now,
                PesoKg = peso,
                TallaCm = talla,
                Imc = imc,
                Clasificacion = CalculosNutricionales.Clasificar(imc),
                Nota = "Actualización de datos físicos desde el perfil",
                RegistradoPorId = actualizadoPorId
            });
        }

        await _db.SaveChangesAsync();
        return (perfil, null);
    }

    // ========================================================================
    // Listado / HU-12: Dashboard
    // ========================================================================
    public async Task<List<EstudianteResumenDto>> ListarEstudiantesAsync(string rol, int usuarioId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);
        var perfiles = await Alcance(rol, usuarioId).ToListAsync();
        var ahora = DateTime.Now;

        return perfiles
            .Select(p => Resumir(p, ahora))
            .OrderBy(e => e.Curso)
            .ThenBy(e => e.Nombre)
            .ToList();
    }

    public async Task<DashboardDto> ObtenerDashboardAsync(string rol, int usuarioId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);
        var perfiles = await Alcance(rol, usuarioId).ToListAsync();
        var ahora = DateTime.Now;
        var inicioSemana = InicioDeSemana(ahora);

        var lista = perfiles
            .Select(p => Resumir(p, ahora))
            .OrderBy(e => e.Curso)
            .ThenBy(e => e.Nombre)
            .ToList();

        var porClasificacion = new Dictionary<string, int>
        {
            [CalculosNutricionales.BajoPeso] = 0,
            [CalculosNutricionales.Normal] = 0,
            [CalculosNutricionales.Sobrepeso] = 0,
            [CalculosNutricionales.Obesidad] = 0
        };

        var alertas = new List<AlertaDto>();
        foreach (var e in lista)
        {
            if (porClasificacion.ContainsKey(e.Clasificacion)) porClasificacion[e.Clasificacion]++;

            var imcTexto = e.Imc.ToString("0.0", CultureInfo.InvariantCulture);
            if (e.Riesgo == "Alto")
            {
                alertas.Add(new AlertaDto
                {
                    EstudianteId = e.Id, Nombre = e.Nombre, Curso = e.Curso, Nivel = "Alto",
                    Motivo = $"IMC {imcTexto} ({e.Clasificacion})"
                });
            }
            else if (e.Riesgo == "Medio")
            {
                alertas.Add(new AlertaDto
                {
                    EstudianteId = e.Id, Nombre = e.Nombre, Curso = e.Curso, Nivel = "Medio",
                    Motivo = $"IMC {imcTexto} ({e.Clasificacion})"
                });
            }

            if (e.DiasSinMedir is int dias && dias > DiasMedicionDesactualizada)
            {
                alertas.Add(new AlertaDto
                {
                    EstudianteId = e.Id, Nombre = e.Nombre, Curso = e.Curso, Nivel = "Medio",
                    Motivo = $"Sin nueva medición hace {dias} días"
                });
            }
        }

        var cursos = lista
            .GroupBy(e => e.Curso)
            .OrderBy(g => g.Key)
            .Select(g => new CursoResumenDto
            {
                Curso = g.Key,
                Total = g.Count(),
                BajoPeso = g.Count(x => x.Clasificacion == CalculosNutricionales.BajoPeso),
                Normal = g.Count(x => x.Clasificacion == CalculosNutricionales.Normal),
                Sobrepeso = g.Count(x => x.Clasificacion == CalculosNutricionales.Sobrepeso),
                Obesidad = g.Count(x => x.Clasificacion == CalculosNutricionales.Obesidad),
                ImcPromedio = Math.Round(g.Average(x => x.Imc), 1)
            })
            .ToList();

        return new DashboardDto
        {
            TotalEstudiantes = lista.Count,
            MedidosEstaSemana = perfiles.Count(p => p.Mediciones.Any(m => m.FechaMedicion >= inicioSemana)),
            EnRiesgo = lista.Count(e => e.Riesgo == "Alto"),
            MedicionDesactualizada = lista.Count(e => e.DiasSinMedir is int d && d > DiasMedicionDesactualizada),
            ImcPromedio = lista.Count == 0 ? 0 : Math.Round(lista.Average(e => e.Imc), 1),
            PorClasificacion = porClasificacion,
            Cursos = cursos,
            Alertas = alertas.OrderBy(a => a.Nivel == "Alto" ? 0 : 1).ThenBy(a => a.Nombre).ToList(),
            Estudiantes = lista
        };
    }

    // ========================================================================
    // HU-11: Reporte nutricional semanal
    // ========================================================================
    public async Task<ReporteSemanalDto> GenerarReporteSemanalAsync(DateTime? semana, string rol, int usuarioId)
    {
        await PerfilReportesSchema.AsegurarAsync(_db);

        var inicio = InicioDeSemana(semana ?? DateTime.Today);
        var finExclusivo = inicio.AddDays(7);
        var perfiles = await Alcance(rol, usuarioId).ToListAsync();

        var filas = new List<FilaReporteSemanalDto>();
        foreach (var p in perfiles.OrderBy(x => x.Curso).ThenBy(x => x.NombreCompleto))
        {
            var mediciones = p.Mediciones.OrderBy(m => m.FechaMedicion).ToList();

            // Estado del estudiante al cierre de la semana. Si aún no existía, no entra al reporte.
            var alCierre = mediciones.LastOrDefault(m => m.FechaMedicion < finExclusivo);
            if (alCierre == null) continue;

            var previa = mediciones.LastOrDefault(m => m.FechaMedicion < inicio);
            var enSemana = mediciones
                .Where(m => m.FechaMedicion >= inicio && m.FechaMedicion < finExclusivo)
                .ToList();

            double? pesoInicial = previa?.PesoKg ?? enSemana.FirstOrDefault()?.PesoKg;
            double? variacion = null;
            if (enSemana.Count > 0 && pesoInicial.HasValue)
                variacion = Math.Round(alCierre.PesoKg - pesoInicial.Value, 1);

            string estado;
            string observacion;
            var riesgo = CalculosNutricionales.NivelRiesgo(alCierre.Clasificacion);

            if (enSemana.Count == 0)
            {
                estado = "Sin medición";
                observacion = "No se registraron mediciones esta semana.";
            }
            else if (riesgo == "Alto")
            {
                estado = "Riesgo";
                observacion = $"IMC en rango de {alCierre.Clasificacion.ToLowerInvariant()}; requiere seguimiento.";
            }
            else if (variacion.HasValue && Math.Abs(variacion.Value) >= VariacionBruscaKg)
            {
                estado = "Cambio brusco";
                var signo = variacion.Value > 0 ? "+" : "";
                observacion = $"Variación de {signo}{variacion.Value.ToString("0.0", CultureInfo.InvariantCulture)} kg en la semana.";
            }
            else if (riesgo == "Medio")
            {
                estado = "Atención";
                observacion = "IMC en rango de sobrepeso.";
            }
            else
            {
                estado = "Normal";
                observacion = "Sin novedades.";
            }

            filas.Add(new FilaReporteSemanalDto
            {
                PerfilId = p.Id,
                Nombre = p.NombreCompleto,
                Curso = p.Curso,
                Objetivo = p.Objetivo,
                PesoInicial = pesoInicial,
                PesoFinal = alCierre.PesoKg,
                VariacionKg = variacion,
                ImcFinal = alCierre.Imc,
                Clasificacion = alCierre.Clasificacion,
                MedicionesSemana = enSemana.Count,
                Estado = estado,
                Observacion = observacion
            });
        }

        var prioridad = new Dictionary<string, int>
        {
            ["Riesgo"] = 0, ["Cambio brusco"] = 1, ["Sin medición"] = 2, ["Atención"] = 3, ["Normal"] = 4
        };

        filas = filas
            .OrderBy(f => prioridad.TryGetValue(f.Estado, out var orden) ? orden : 9)
            .ThenBy(f => f.Curso)
            .ThenBy(f => f.Nombre)
            .ToList();

        return new ReporteSemanalDto
        {
            Inicio = inicio,
            Fin = inicio.AddDays(6),
            TotalEstudiantes = filas.Count,
            ConMedicion = filas.Count(f => f.MedicionesSemana > 0),
            SinMedicion = filas.Count(f => f.MedicionesSemana == 0),
            EnRiesgo = filas.Count(f => f.Estado == "Riesgo"),
            Filas = filas
        };
    }

    public static string GenerarCsv(ReporteSemanalDto reporte)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Estudiante;Curso;Objetivo;Peso inicial (kg);Peso final (kg);Variación (kg);IMC;Clasificación;Mediciones en la semana;Estado;Observación");

        foreach (var f in reporte.Filas)
        {
            sb.AppendLine(string.Join(";", new[]
            {
                Csv(f.Nombre), Csv(f.Curso), Csv(f.Objetivo),
                Num(f.PesoInicial), Num(f.PesoFinal), Num(f.VariacionKg), Num(f.ImcFinal),
                Csv(f.Clasificacion), f.MedicionesSemana.ToString(CultureInfo.InvariantCulture),
                Csv(f.Estado), Csv(f.Observacion)
            }));
        }

        return sb.ToString();
    }

    // ========================================================================
    // Helpers
    // ========================================================================
    public static DateTime InicioDeSemana(DateTime fecha)
    {
        var diferencia = ((int)fecha.DayOfWeek + 6) % 7; // lunes = 0
        return fecha.Date.AddDays(-diferencia);
    }

    /// <summary>Docente: solo los estudiantes que registró. Admin y Nutricionista: todos.</summary>
    private IQueryable<PerfilEstudiante> Alcance(string rol, int usuarioId)
    {
        IQueryable<PerfilEstudiante> consulta = _db.PerfilesEstudiantes
            .AsNoTracking()
            .Include(p => p.Mediciones);

        if (rol == "Docente")
            consulta = consulta.Where(p => p.RegistradoPorId == usuarioId);

        return consulta;
    }

    private static EstudianteResumenDto Resumir(PerfilEstudiante p, DateTime ahora)
    {
        var ultima = p.Mediciones.OrderByDescending(m => m.FechaMedicion).FirstOrDefault();

        return new EstudianteResumenDto
        {
            Id = p.Id,
            Nombre = p.NombreCompleto,
            Curso = p.Curso,
            Objetivo = p.Objetivo,
            Edad = p.Edad,
            PesoKg = p.PesoKg,
            TallaCm = p.TallaCm,
            Imc = p.Imc,
            Clasificacion = p.Clasificacion,
            Riesgo = CalculosNutricionales.NivelRiesgo(p.Clasificacion),
            UltimaMedicion = ultima?.FechaMedicion,
            DiasSinMedir = ultima == null ? (int?)null : Math.Max(0, (int)(ahora.Date - ultima.FechaMedicion.Date).TotalDays)
        };
    }

    private static string? ValidarMedidas(double? peso, double? talla)
    {
        if (peso is null || peso < 10 || peso > 200) return "El peso debe estar entre 10 y 200 kg.";
        if (talla is null || talla < 80 || talla > 230) return "La talla debe estar entre 80 y 230 cm.";
        return null;
    }

    private static string Num(double? valor) =>
        valor.HasValue ? valor.Value.ToString("0.0", CultureInfo.InvariantCulture) : string.Empty;

    private static string Csv(string? valor)
    {
        valor ??= string.Empty;

        // Evita inyección de fórmulas al abrir el CSV en Excel.
        if (valor.Length > 0 && "=+-@".IndexOf(valor[0]) >= 0) valor = "'" + valor;

        if (valor.Contains(';') || valor.Contains('"') || valor.Contains('\n') || valor.Contains('\r'))
            return "\"" + valor.Replace("\"", "\"\"") + "\"";

        return valor;
    }
}
