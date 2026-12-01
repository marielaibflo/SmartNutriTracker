using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;

namespace SmartNutriTracker.Web.Modules.Recomendaciones.Services;

/// <summary>
/// Equipo 5 – Motor de recomendaciones (lógica pura, sin base de datos).
/// HU-26 calcula calorías y macronutrientes; HU-24 decide la estrategia según el IMC;
/// HU-25 aplica el objetivo que asignó el nutricionista; HU-23 arma el menú del día con el catálogo real.
/// Reutiliza las fórmulas del Equipo 3 (OMS 2007 para IMC por edad y Schofield para el gasto energético).
/// </summary>
public static class MotorRecomendacion
{
    public static readonly string[] Objetivos = { "Ganar peso", "Mantener peso", "Bajar peso" };

    /// <summary>Convierte el objetivo del Equipo 3 ("Recuperar peso", "Controlar peso"...) al del PDF.</summary>
    public static string NormalizarObjetivo(string? objetivo) => objetivo?.Trim().ToLowerInvariant() switch
    {
        "ganar peso" or "recuperar peso" or "ganar" => "Ganar peso",
        "bajar peso" or "controlar peso" or "bajar" => "Bajar peso",
        _ => "Mantener peso"
    };

    public static string ObjetivoSugerido(string estado) => NormalizarObjetivo(DiagnosticoNutricional.ObjetivoPara(estado));

    // ------------------------------------------------------------ HU-24 / HU-25 / HU-26

    public static RequerimientoDto CalcularRequerimiento(PerfilCalculoDto p, double? caloriasConfirmadas = null)
    {
        var edadMeses = p.EdadMeses ?? p.EdadAnios * 12 + 6;
        var hoy = DateTime.Today;
        var (imc, _, z, estado, referencia) = DiagnosticoNutricional.EvaluarImc(p.PesoKg, p.TallaCm, hoy.AddMonths(-edadMeses), p.Sexo, hoy);
        var r = new RequerimientoDto
        {
            Imc = Math.Round(imc, 1), ZScore = z, EstadoNutricional = estado, Referencia = referencia,
            Objetivo = NormalizarObjetivo(p.Objetivo)
        };

        // HU-25: el objetivo no puede ir en contra de la salud (ej. bajar de peso con delgadez).
        var delgadez = estado is "Delgadez" or "Delgadez severa";
        var exceso = estado is "Sobrepeso" or "Obesidad";
        if (r.Objetivo == "Bajar peso" && !exceso)
        {
            r.Advertencias.Add($"El objetivo \"Bajar peso\" no es adecuado con estado \"{estado}\": se calcula para mantener el peso.");
            r.Objetivo = "Mantener peso";
        }
        if (r.Objetivo == "Ganar peso" && exceso)
        {
            r.Advertencias.Add($"El objetivo \"Ganar peso\" no es adecuado con estado \"{estado}\": se calcula para mantener el peso.");
            r.Objetivo = "Mantener peso";
        }

        // HU-26: Schofield × actividad × objetivo (con peso ajustado si hay exceso de peso).
        var pesoCalculo = DiagnosticoNutricional.PesoParaCalculo(p.PesoKg, p.TallaCm, edadMeses, p.Sexo, estado);
        var basal = DiagnosticoNutricional.MetabolismoBasal(pesoCalculo, edadMeses / 12, p.Sexo);
        var factorObjetivo = r.Objetivo switch { "Ganar peso" => estado == "Delgadez severa" ? 1.15 : 1.10, "Bajar peso" => estado == "Obesidad" ? 0.85 : 0.90, _ => 1.0 };
        var calculadas = basal * DiagnosticoNutricional.FactorActividad(p.NivelActividad) * factorObjetivo;
        calculadas = Math.Max(calculadas, basal * 1.2); // nunca por debajo de lo mínimo para un escolar
        r.CaloriasDia = caloriasConfirmadas is > 0 ? caloriasConfirmadas.Value : Math.Round(calculadas / 50) * 50;

        var pctProteina = r.Objetivo switch { "Ganar peso" => 18, "Bajar peso" => 20, _ => 15 };
        var pctGrasa = r.Objetivo == "Bajar peso" ? 28 : 30;
        var pctCarbo = 100 - pctProteina - pctGrasa;
        r.Proteinas = new MacroDto("Proteínas", Math.Round(r.CaloriasDia * pctProteina / 100 / 4), pctProteina, Math.Round(r.CaloriasDia * pctProteina / 100));
        r.Carbohidratos = new MacroDto("Carbohidratos", Math.Round(r.CaloriasDia * pctCarbo / 100 / 4), pctCarbo, Math.Round(r.CaloriasDia * pctCarbo / 100));
        r.Grasas = new MacroDto("Grasas", Math.Round(r.CaloriasDia * pctGrasa / 100 / 9), pctGrasa, Math.Round(r.CaloriasDia * pctGrasa / 100));
        r.CaloriasPorComida = DiagnosticoNutricional.DistribucionComidas.ToDictionary(k => k.Key, k => Math.Round(r.CaloriasDia * k.Value));
        r.VasosAgua = (int)Math.Clamp(Math.Ceiling(p.PesoKg * 35 / 250), 6, 10);

        // HU-24: estrategia según el estado nutricional.
        if (delgadez)
        {
            r.Estrategia = "Aumentar la energía y las proteínas con comidas frecuentes y alimentos nutritivos.";
            r.Priorizar.AddRange(new[] { "Carnes, huevo y legumbres en almuerzo y cena", "Lácteos enteros", "Frutos secos, palta y aceite de oliva", "Cereales y tubérculos en cada comida" });
            r.Limitar.AddRange(new[] { "Saltarse comidas", "Bebidas azucaradas que quitan el apetito" });
        }
        else if (exceso)
        {
            r.Estrategia = "Controlar la energía sin dietas restrictivas: más verduras, frutas y proteínas magras; menos azúcares y frituras.";
            r.Priorizar.AddRange(new[] { "Verduras en almuerzo y cena (medio plato)", "Frutas enteras en lugar de jugos", "Lácteos descremados", "Proteínas magras y legumbres" });
            r.Limitar.AddRange(new[] { "Bebidas azucaradas y golosinas", "Frituras y comida rápida", "Galletas, miel y pan en exceso" });
        }
        else
        {
            r.Estrategia = "Mantener un plato equilibrado: mitad verduras y frutas, un cuarto proteínas y un cuarto cereales o tubérculos.";
            r.Priorizar.AddRange(new[] { "Variedad de frutas y verduras de colores", "Cereales integrales", "Proteínas de buena calidad" });
            r.Limitar.AddRange(new[] { "Bebidas azucaradas", "Comida rápida más de una vez por semana" });
        }
        r.Consejos.Add($"Toma al menos {r.VasosAgua} vasos de agua al día.");
        r.Consejos.Add("Desayuna antes de clases y no te saltes comidas.");
        r.Consejos.Add(edadMeses < 156 ? "Duerme entre 9 y 12 horas." : "Duerme entre 8 y 10 horas.");
        r.Consejos.Add("Haz al menos 60 minutos de actividad física al día.");

        if (estado is "Delgadez severa" or "Obesidad")
        {
            r.RequiereMedico = true;
            r.Advertencias.Add("Este estado requiere control médico: las recomendaciones son generales; el estudiante debe consultar con su médico.");
        }
        return r;
    }

    // ------------------------------------------------------------ HU-23: menú del día

    private record Ranura(string[] Categorias, double Parte, string Rol);

    private static readonly Dictionary<string, Ranura[]> Plantillas = new()
    {
        ["Desayuno"] = new[] { new Ranura(new[] { "Lácteos" }, 0.30, "lacteo"), new Ranura(new[] { "Cereales" }, 0.45, "cereal"), new Ranura(new[] { "Frutas" }, 0.25, "fruta") },
        ["Almuerzo"] = new[] { new Ranura(new[] { "Carnes", "Legumbres" }, 0.38, "proteina"), new Ranura(new[] { "Cereales", "Verduras" }, 0.34, "energia"), new Ranura(new[] { "Verduras" }, 0.13, "verdura"), new Ranura(new[] { "Frutas" }, 0.15, "fruta") },
        ["Merienda"] = new[] { new Ranura(new[] { "Frutas" }, 0.40, "fruta"), new Ranura(new[] { "Lácteos" }, 0.35, "lacteo"), new Ranura(new[] { "Grasas saludables", "Cereales" }, 0.25, "extra") },
        ["Cena"] = new[] { new Ranura(new[] { "Carnes", "Legumbres", "Otros" }, 0.42, "proteina"), new Ranura(new[] { "Verduras" }, 0.20, "verdura"), new Ranura(new[] { "Cereales", "Verduras" }, 0.38, "energia") }
    };

    private static readonly string[] Descripciones =
    {
        "Energía equilibrada para empezar las clases.",
        "Plato equilibrado: proteína, energía y verduras.",
        "Micronutrientes y energía para la tarde.",
        "Cena liviana con proteína y verduras."
    };

    /// <summary>Alimentos que no se usan por alergias o restricciones escritas por el nutricionista.</summary>
    public static HashSet<int> Excluidos(IEnumerable<Alimento> alimentos, string? alergias)
    {
        var excluidos = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(alergias)) return excluidos;
        var texto = alergias.ToLowerInvariant();
        bool Contiene(params string[] claves) => claves.Any(texto.Contains);

        foreach (var a in alimentos)
        {
            var n = a.Nombre.ToLowerInvariant();
            if (Contiene("lactosa", "leche", "lácteo", "lacteo") && (a.Categoria == "Lácteos")) excluidos.Add(a.Id);
            if (Contiene("gluten", "trigo", "celiac", "celíac") && new[] { "pan", "fideo", "galleta", "avena" }.Any(n.Contains)) excluidos.Add(a.Id);
            if (Contiene("maní", "mani", "cacahuate") && n.Contains("maní")) excluidos.Add(a.Id);
            if (Contiene("frutos secos", "nuez", "nueces", "almendra") && (n.Contains("almendra") || n.Contains("maní"))) excluidos.Add(a.Id);
            if (Contiene("pescado", "marisco") && new[] { "salmón", "trucha", "atún" }.Any(n.Contains)) excluidos.Add(a.Id);
            if (Contiene("huevo") && n.Contains("huevo")) excluidos.Add(a.Id);
            // Cualquier palabra de 4+ letras escrita en las alergias que aparezca en el nombre del alimento.
            foreach (var palabra in texto.Split(new[] { ' ', ',', ';', '.', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 4))
                if (n.Contains(palabra)) excluidos.Add(a.Id);
        }
        return excluidos;
    }

    public static List<ComidaRecomendadaDto> GenerarMenu(RequerimientoDto req, IReadOnlyList<Alimento> catalogo,
        int semilla, ISet<int>? excluidos = null)
    {
        var azar = new Random(semilla);
        var exceso = req.EstadoNutricional is "Sobrepeso" or "Obesidad";
        var delgadez = req.EstadoNutricional is "Delgadez" or "Delgadez severa";
        var disponibles = catalogo.Where(a => a.Calorias > 0 && a.Categoria != "Bebidas" && excluidos?.Contains(a.Id) != true).ToList();
        var usados = new HashSet<int>();
        var resultado = new List<ComidaRecomendadaDto>();
        var i = 0;

        foreach (var (tipo, ranuras) in Plantillas)
        {
            var metaComida = req.CaloriasPorComida.TryGetValue(tipo, out var k) ? k : req.CaloriasDia / 4;

            // Se prueban varias combinaciones y se queda la que mejor cumple los rangos del semáforo
            // (calorías y macronutrientes de esa comida para este estudiante).
            // Se guardan todas las combinaciones y luego se elige al azar entre las de mejor semáforo,
            // así el menú cumple los rangos y además varía entre días y opciones.
            var opciones = new List<(double puntaje, List<MenuItemDto> items, ResumenNutricionalDto resumen, List<MenuItemReadDto> calc)>();
            for (var intento = 0; intento < 40; intento++)
            {
                var elegidos = new List<(Alimento a, double parte)>();
                foreach (var ranura in ranuras)
                {
                    var candidatos = disponibles.Where(a => ranura.Categorias.Contains(a.Categoria) && !usados.Contains(a.Id)
                        && !elegidos.Any(x => x.a.Id == a.Id) && Apropiado(a, ranura.Rol, tipo, exceso)).ToList();
                    if (candidatos.Count == 0) continue;
                    var elegido = candidatos
                        .Select(a => (a, puntaje: azar.NextDouble() + Preferencia(a, exceso, delgadez)))
                        .OrderByDescending(x => x.puntaje).First().a;
                    elegidos.Add((elegido, ranura.Parte));
                }
                if (elegidos.Count == 0) break;

                // Primera pasada de porciones y ajuste proporcional para acercarse a la meta de la comida.
                var parteTotal = elegidos.Sum(x => x.parte);
                var items = elegidos.Select(x => Porcion(x.a, metaComida * x.parte / parteTotal)).ToList();
                var kcal = Calcular(items, catalogo).Sum(c => c.Calorias);
                if (kcal > 0)
                {
                    var factor = Math.Clamp(metaComida / kcal, 0.6, 1.8);
                    items = elegidos.Select(x => Porcion(x.a, metaComida * x.parte / parteTotal * factor)).ToList();
                }

                var calculados = Calcular(items, catalogo);
                var resumen = NutricionCalculadora.CalcularResumen(tipo, calculados, req.CaloriasDia);
                var puntaje = (resumen.Semaforo == "Verde" ? 0 : resumen.Semaforo == "Amarillo" ? 10 : 100)
                    + new[] { resumen.Calorias, resumen.Proteinas, resumen.Carbohidratos, resumen.Grasas }
                        .Sum(n => n.Estado == "Optimo" ? 0 : Math.Abs(n.Valor - (n.Minimo + n.Maximo) / 2) / Math.Max(1, n.Maximo));
                opciones.Add((puntaje, items, resumen, calculados));
            }

            List<MenuItemDto>? mejorItems = null;
            ResumenNutricionalDto? mejorResumen = null;
            List<MenuItemReadDto>? mejorCalc = null;
            if (opciones.Count > 0)
            {
                var mejor = opciones.Min(o => o.puntaje);
                var nivel = Math.Floor(mejor / 10);
                var buenas = opciones.Where(o => Math.Floor(o.puntaje / 10) == nivel && o.puntaje <= mejor + 2).ToList();
                var elegida = buenas[azar.Next(buenas.Count)];
                (mejorItems, mejorResumen, mejorCalc) = (elegida.items, elegida.resumen, elegida.calc);
            }
            if (mejorItems == null || mejorResumen == null || mejorCalc == null) { i++; continue; }

            foreach (var it in mejorItems) usados.Add(it.AlimentoId);
            resultado.Add(new ComidaRecomendadaDto
            {
                TipoComida = tipo,
                Titulo = Titulo(mejorCalc.Select(c => c.Nombre).ToList()),
                Descripcion = Descripciones[Math.Min(i, Descripciones.Length - 1)],
                CaloriasMeta = metaComida,
                Items = mejorItems,
                Resumen = mejorResumen
            });
            i++;
        }
        return resultado;
    }

    private static List<MenuItemReadDto> Calcular(List<MenuItemDto> items, IReadOnlyList<Alimento> catalogo) =>
        items.Select(it => NutricionCalculadora.CalcularItem(catalogo.First(a => a.Id == it.AlimentoId), it.Cantidad, it.Unidad)).ToList();

    /// <summary>Evita combinaciones raras (papa en el desayuno, miel en la cena) y ultraprocesados si hay exceso de peso.</summary>
    private static bool Apropiado(Alimento a, string rol, string tipo, bool exceso)
    {
        var n = a.Nombre.ToLowerInvariant();
        if (exceso && (n.Contains("galleta") || n.Contains("miel") || n.Contains("leche entera") || a.Categoria == "Grasas saludables" && a.Calorias > 500)) return false;
        if (rol == "cereal" && (n.Contains("fideo") || n.Contains("arroz") || n.Contains("choclo") || n.Contains("quinua"))) return false;
        if (rol == "energia" && a.Categoria == "Verduras" && !n.Contains("papa")) return false;
        if (rol == "energia" && (n.Contains("avena") || n.Contains("galleta"))) return false;
        if (rol == "verdura" && n.Contains("papa")) return false;
        if (rol == "proteina" && a.Categoria == "Otros" && !n.Contains("huevo")) return false;
        if (rol == "extra" && a.Categoria == "Cereales" && !(n.Contains("pan") || n.Contains("avena") || n.Contains("galleta"))) return false;
        if (a.Categoria == "Grasas saludables" && n.Contains("aceite")) return false;
        return true;
    }

    private static double Preferencia(Alimento a, bool exceso, bool delgadez)
    {
        var semaforo = NutricionCalculadora.SemaforoAlimento(a.Calorias, a.Grasas);
        if (exceso) return semaforo == "Verde" ? 0.6 : semaforo == "Amarillo" ? 0.1 : -0.5;
        if (delgadez) return a.Calorias >= 150 ? 0.4 : 0;
        return 0;
    }

    /// <summary>Cantidad para llegar a las calorías de la ranura, entre media y 2,5 porciones sugeridas.</summary>
    public static MenuItemDto Porcion(Alimento a, double kcalMeta)
    {
        var porcion = NutricionCalculadora.PorcionEnGramos(a);
        var gramos = a.Calorias > 0 ? kcalMeta / a.Calorias * 100 : porcion;
        gramos = Math.Clamp(gramos, porcion * 0.5, porcion * 2.5);
        if (a.UnidadPorcion == "unid")
        {
            var unidades = Math.Max(0.5, Math.Round(gramos / (a.PesoUnidadGramos ?? 100) * 2) / 2);
            return new MenuItemDto { AlimentoId = a.Id, Cantidad = unidades, Unidad = "unid" };
        }
        var redondeo = gramos >= 100 ? 10 : 5;
        return new MenuItemDto { AlimentoId = a.Id, Cantidad = Math.Max(redondeo, Math.Round(gramos / redondeo) * redondeo), Unidad = a.UnidadPorcion };
    }

    private static string Titulo(List<string> nombres) => nombres.Count switch
    {
        0 => "—",
        1 => nombres[0],
        _ => string.Join(", ", nombres.Take(nombres.Count - 1)) + " y " + nombres[^1].ToLowerInvariant()
    };
}
