namespace SmartNutriTracker.Web.Modules.Notificaciones.Services;

/// <summary>Un día de hábitos de un estudiante, con las calorías que registró como consumidas.</summary>
public record DiaHabitos(DateTime Fecha, int? VasosAgua, double? HorasSueno, int? BebidasAzucaradas, bool? ComidaRapida,
    double Calorias, bool TieneConsumos);

/// <summary>Alerta detectada por una regla. La clave identifica la regla y el período para no repetirla.</summary>
public record AlertaDetectada(string Clave, string Severidad, string Titulo, string Mensaje);

/// <summary>
/// HU-27: reglas que detectan cuándo un estudiante supera los límites saludables, con los datos del Módulo 04.
/// Son funciones puras (sin base de datos) para probarlas fácilmente.
/// </summary>
public static class ReglasAlertas
{
    public const double ExcesoCaloriasMedio = 1.20;
    public const double ExcesoCaloriasAlto = 1.40;
    public const int AguaMinima = 4;
    public const double SuenoMinimo = 7;
    public const int BebidasLimite = 3;
    public const int BebidasAlto = 5;
    public const int ComidaRapidaSemana = 3;
    public const int DiasSeguidos = 3;

    /// <summary>Lunes de la semana de una fecha (para agrupar la alerta semanal de comida rápida).</summary>
    public static DateTime InicioSemana(DateTime fecha)
    {
        var d = fecha.Date;
        return d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    }

    /// <param name="dias">Registros de hábitos (cualquier orden). Se analizan los últimos 7 días hasta <paramref name="hoy"/>.</param>
    /// <param name="caloriasMeta">Calorías diarias recomendadas para el estudiante.</param>
    public static List<AlertaDetectada> Evaluar(IEnumerable<DiaHabitos> dias, double caloriasMeta, DateTime hoy, string nombre)
    {
        var alertas = new List<AlertaDetectada>();
        var semana = dias.Where(d => d.Fecha.Date <= hoy.Date && d.Fecha.Date > hoy.Date.AddDays(-7))
            .OrderBy(d => d.Fecha).ToList();
        if (semana.Count == 0) return alertas;

        // 1) Calorías consumidas por encima del requerimiento (hoy y ayer).
        if (caloriasMeta > 0)
        {
            foreach (var d in semana.Where(d => d.TieneConsumos && d.Fecha.Date >= hoy.Date.AddDays(-1)))
            {
                var proporcion = d.Calorias / caloriasMeta;
                if (proporcion < ExcesoCaloriasMedio) continue;
                alertas.Add(new AlertaDetectada($"kcal:{d.Fecha:yyyyMMdd}", proporcion >= ExcesoCaloriasAlto ? "Alta" : "Media",
                    "Exceso de calorías",
                    $"{nombre} consumió {Math.Round(d.Calorias)} kcal el {d.Fecha:dd/MM} ({Math.Round(proporcion * 100)} % de sus {Math.Round(caloriasMeta)} kcal recomendadas)."));
            }
        }

        // 2) y 3) Agua y sueño por debajo del mínimo varios días seguidos.
        var agua = UltimaRacha(semana, d => d.VasosAgua is int v && v < AguaMinima);
        if (agua.Count >= DiasSeguidos)
            alertas.Add(new AlertaDetectada($"agua:{agua[^1].Fecha:yyyyMMdd}", "Media", "Consumo de agua bajo",
                $"{nombre} tomó menos de {AguaMinima} vasos de agua durante {agua.Count} días seguidos (último: {agua[^1].VasosAgua} vasos el {agua[^1].Fecha:dd/MM})."));

        var sueno = UltimaRacha(semana, d => d.HorasSueno is double h && h < SuenoMinimo);
        if (sueno.Count >= DiasSeguidos)
            alertas.Add(new AlertaDetectada($"sueno:{sueno[^1].Fecha:yyyyMMdd}", "Media", "Pocas horas de sueño",
                $"{nombre} durmió menos de {SuenoMinimo} horas durante {sueno.Count} días seguidos."));

        // 4) Bebidas azucaradas en exceso (hoy y ayer).
        foreach (var d in semana.Where(d => d.BebidasAzucaradas >= BebidasLimite && d.Fecha.Date >= hoy.Date.AddDays(-1)))
            alertas.Add(new AlertaDetectada($"bebidas:{d.Fecha:yyyyMMdd}", d.BebidasAzucaradas >= BebidasAlto ? "Alta" : "Media",
                "Exceso de bebidas azucaradas",
                $"{nombre} tomó {d.BebidasAzucaradas} bebidas azucaradas el {d.Fecha:dd/MM} (límite recomendado: menos de {BebidasLimite})."));

        // 5) Comida rápida frecuente en la semana.
        var rapida = semana.Count(d => d.ComidaRapida == true);
        if (rapida >= ComidaRapidaSemana)
            alertas.Add(new AlertaDetectada($"rapida:{InicioSemana(hoy):yyyyMMdd}", "Media", "Comida rápida frecuente",
                $"{nombre} comió comida rápida {rapida} días en los últimos 7 días."));

        return alertas;
    }

    /// <summary>Días consecutivos que cumplen la condición, terminando en el último registro.</summary>
    public static List<DiaHabitos> UltimaRacha(List<DiaHabitos> ordenados, Func<DiaHabitos, bool> condicion)
    {
        var racha = new List<DiaHabitos>();
        for (var i = ordenados.Count - 1; i >= 0; i--)
        {
            var d = ordenados[i];
            if (!condicion(d)) break;
            if (racha.Count > 0 && (racha[^1].Fecha.Date - d.Fecha.Date).TotalDays != 1) break;
            racha.Add(d);
        }
        racha.Reverse();
        return racha;
    }
}
