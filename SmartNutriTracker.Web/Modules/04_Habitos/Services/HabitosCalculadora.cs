using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Services;

/// <summary>
/// Reglas de hábitos saludables (lógica pura, sin base de datos: fácil de probar).
/// Recomendaciones para escolares: OMS (actividad 60 min/día), Academia Americana de Medicina del Sueño
/// (9–12 h de 6 a 12 años, 8–10 h de 13 a 18), ≥ 5 porciones de frutas y verduras, ≤ 2 h de pantalla recreativa.
/// </summary>
public static class HabitosCalculadora
{
    public const int DiasEdicionEstudiante = 7;
    public const double UmbralTendencia = 5;

    /// <summary>Metas recomendadas según la edad cuando el nutricionista aún no asignó metas propias.</summary>
    public static MetaHabitos MetasPorDefecto(int edad) => new()
    {
        HorasSuenoMin = edad <= 12 ? 9 : 8,
        VasosAguaMin = edad <= 13 ? 6 : 8,
        MinutosActividadMin = 60,
        PorcionesFrutasVerdurasMin = 5,
        HorasPantallaMax = 2,
        BebidasAzucaradasMax = 1
    };

    /// <summary>Evalúa cada meta del día. Cumplida = null cuando el estudiante no registró ese dato.</summary>
    public static List<MetaDiaDto> EvaluarMetas(RegistroHabito? r, MetaHabitos m)
    {
        static string F(double v) => v.ToString("0.#");
        return new List<MetaDiaDto>
        {
            new("agua", "Agua", "💧", r?.VasosAgua is int a ? $"{a} vasos" : "—", $"≥ {m.VasosAguaMin} vasos", r?.VasosAgua is int a2 ? a2 >= m.VasosAguaMin : null),
            new("sueno", "Sueño", "😴", r?.HorasSueno is double s ? $"{F(s)} h" : "—", $"≥ {F(m.HorasSuenoMin)} h", r?.HorasSueno is double s2 ? s2 >= m.HorasSuenoMin : null),
            new("actividad", "Actividad física", "🏃", r?.MinutosActividad is int ac ? $"{ac} min" : "—", $"≥ {m.MinutosActividadMin} min", r?.MinutosActividad is int ac2 ? ac2 >= m.MinutosActividadMin : null),
            new("frutas", "Frutas y verduras", "🥦", r?.PorcionesFrutasVerduras is int f ? $"{f} porciones" : "—", $"≥ {m.PorcionesFrutasVerdurasMin} porciones", r?.PorcionesFrutasVerduras is int f2 ? f2 >= m.PorcionesFrutasVerdurasMin : null),
            new("desayuno", "Desayuno", "🍳", r?.Desayuno is bool d ? (d ? "Sí" : "No") : "—", "Sí", r?.Desayuno),
            new("pantalla", "Pantallas", "📱", r?.HorasPantalla is double p ? $"{F(p)} h" : "—", $"≤ {F(m.HorasPantallaMax)} h", r?.HorasPantalla is double p2 ? p2 <= m.HorasPantallaMax : null),
            new("bebidas", "Bebidas azucaradas", "🥤", r?.BebidasAzucaradas is int b ? $"{b}" : "—", $"≤ {m.BebidasAzucaradasMax}", r?.BebidasAzucaradas is int b2 ? b2 <= m.BebidasAzucaradasMax : null),
            new("comidaRapida", "Sin comida rápida", "🍔", r?.ComidaRapida is bool c ? (c ? "Comí" : "No comí") : "—", "No comer", r?.ComidaRapida is bool c2 ? !c2 : null)
        };
    }

    /// <summary>Puntaje del día 0–100 = metas cumplidas / metas con dato. null si no registró ningún hábito.</summary>
    public static int? Puntaje(IEnumerable<MetaDiaDto> metas)
    {
        var evaluadas = metas.Where(x => x.Cumplida != null).ToList();
        if (evaluadas.Count == 0) return null;
        return (int)Math.Round(100.0 * evaluadas.Count(x => x.Cumplida == true) / evaluadas.Count);
    }

    /// <summary>Compara dos promedios: "Mejorando", "Retroceso", "Estable" o "Sin datos".</summary>
    public static string Tendencia(double? actual, double? anterior, bool masEsMejor = true, double umbral = UmbralTendencia)
    {
        if (actual is null || anterior is null) return "Sin datos";
        var diferencia = (actual.Value - anterior.Value) * (masEsMejor ? 1 : -1);
        if (diferencia >= umbral) return "Mejorando";
        if (diferencia <= -umbral) return "Retroceso";
        return "Estable";
    }

    /// <summary>Días seguidos con registro, contando hacia atrás desde hoy (o desde ayer si hoy aún no registró).</summary>
    public static int Racha(IEnumerable<DateTime> fechasRegistradas, DateTime hoy)
    {
        var dias = fechasRegistradas.Select(f => f.Date).ToHashSet();
        var d = dias.Contains(hoy.Date) ? hoy.Date : hoy.Date.AddDays(-1);
        var racha = 0;
        while (dias.Contains(d)) { racha++; d = d.AddDays(-1); }
        return racha;
    }

    /// <summary>¿Puede este rol modificar el registro de esta fecha? (HU-22)</summary>
    public static (bool Puede, string? Motivo) PuedeEditar(DateTime fecha, DateTime hoy, bool esPersonalDeSalud)
    {
        if (fecha.Date > hoy.Date) return (false, "No se pueden registrar hábitos de días que todavía no pasaron.");
        if (!esPersonalDeSalud && (hoy.Date - fecha.Date).TotalDays > DiasEdicionEstudiante)
            return (false, $"Solo puedes registrar o corregir los últimos {DiasEdicionEstudiante} días. Para corregir un día anterior pide ayuda a tu nutricionista.");
        return (true, null);
    }

    public static string Normalizar(string? tipoComida) => tipoComida?.Trim().ToLowerInvariant() switch
    {
        "desayuno" => "Desayuno",
        "almuerzo" => "Almuerzo",
        "merienda" => "Merienda",
        "cena" => "Cena",
        "snack" or "otro" => "Snack",
        _ => string.Empty
    };

    public static readonly string[] Comidas = { "Desayuno", "Almuerzo", "Merienda", "Cena", "Snack" };
}
