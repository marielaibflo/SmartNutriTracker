using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>
/// HU-15 y HU-17: reglas nutricionales del módulo.
/// - Convierte cantidades (g, ml, unid) a gramos.
/// - Calcula calorías y macronutrientes de cada alimento y del menú completo.
/// - Compara con rangos recomendados por tipo de comida para un estudiante escolar
///   y asigna el semáforo Verde / Amarillo / Rojo con recomendaciones.
/// Es una clase estática y pura (sin base de datos) para poder probarla fácilmente.
/// </summary>
public static class NutricionCalculadora
{
    /// <summary>Un alimento es "saludable" (verde) si por 100 g tiene como máximo 200 kcal y 10 g de grasa.</summary>
    public const double SaludableMaxCalorias = 200;
    public const double SaludableMaxGrasas = 10;

    /// <summary>Rango recomendado (mínimo y máximo) de un nutriente.</summary>
    public record Rango(double Min, double Max);

    /// <summary>Rangos de referencia por tipo de comida para un estudiante escolar (≈ 2000 kcal/día).</summary>
    public record RangosComida(Rango Calorias, Rango Proteinas, Rango Carbohidratos, Rango Grasas);

    public static readonly IReadOnlyDictionary<string, RangosComida> Rangos = new Dictionary<string, RangosComida>
    {
        ["Desayuno"] = new(new(300, 500), new(15, 30), new(40, 75), new(8, 18)),
        ["Almuerzo"] = new(new(500, 800), new(25, 45), new(60, 110), new(15, 30)),
        ["Merienda"] = new(new(150, 300), new(5, 15), new(20, 45), new(4, 12)),
        ["Cena"] = new(new(400, 650), new(20, 40), new(45, 85), new(10, 25)),
    };

    public static RangosComida ObtenerRangos(string tipoComida) =>
        Rangos.TryGetValue(Catalogos.NormalizarTipoComida(tipoComida) ?? "Desayuno", out var r) ? r : Rangos["Desayuno"];

    // ------------------------------------------------------------------
    // Alimentos (HU-15)
    // ------------------------------------------------------------------

    /// <summary>Semáforo de un alimento por su densidad calórica (por 100 g).</summary>
    public static string SemaforoAlimento(double calorias, double grasas)
    {
        if (calorias <= SaludableMaxCalorias && grasas <= SaludableMaxGrasas) return "Verde";
        if (calorias > 400 || grasas > 20) return "Rojo";
        return "Amarillo";
    }

    /// <summary>Gramos que pesa la porción sugerida del alimento.</summary>
    public static double PorcionEnGramos(Alimento a) =>
        a.UnidadPorcion == "unid" ? a.PorcionSugerida * (a.PesoUnidadGramos ?? 100) : a.PorcionSugerida;

    /// <summary>Convierte una cantidad a gramos. Para "unid" usa el peso por unidad del alimento (o 100 g si no tiene).</summary>
    public static double ConvertirAGramos(Alimento a, double cantidad, string unidad) =>
        Catalogos.NormalizarUnidad(unidad) == "unid" ? cantidad * (a.PesoUnidadGramos ?? 100) : cantidad;

    public static string EstadoPorcion(Alimento a, double gramos)
    {
        var porcion = PorcionEnGramos(a);
        if (porcion <= 0) return "Adecuado";
        var ratio = gramos / porcion;
        if (ratio < 0.5) return "Porción baja";
        if (ratio > 2) return "Porción alta";
        return "Adecuado";
    }

    public static MenuItemReadDto CalcularItem(Alimento a, double cantidad, string unidad)
    {
        var gramos = ConvertirAGramos(a, cantidad, unidad);
        var factor = gramos / 100.0;
        return new MenuItemReadDto
        {
            AlimentoId = a.Id,
            Nombre = a.Nombre,
            Icono = a.Icono,
            Categoria = a.Categoria,
            Cantidad = cantidad,
            Unidad = Catalogos.NormalizarUnidad(unidad) ?? "g",
            Gramos = Math.Round(gramos, 1),
            Calorias = Math.Round(a.Calorias * factor, 1),
            Proteinas = Math.Round(a.Proteinas * factor, 1),
            Carbohidratos = Math.Round(a.Carbohidratos * factor, 1),
            Grasas = Math.Round(a.Grasas * factor, 1),
            EstadoPorcion = EstadoPorcion(a, gramos)
        };
    }

    // ------------------------------------------------------------------
    // Menús (HU-17)
    // ------------------------------------------------------------------

    /// <param name="caloriasDia">
    /// Requerimiento diario del estudiante (de su última evaluación confirmada). Si viene, los rangos se
    /// personalizan para ese estudiante; si es null se usan los rangos generales por tipo de comida.
    /// </param>
    public static ResumenNutricionalDto CalcularResumen(string tipoComida, IEnumerable<MenuItemReadDto> items,
        double? caloriasDia = null, string? etiquetaEstudiante = null)
    {
        var lista = items.ToList();
        var tipo = Catalogos.NormalizarTipoComida(tipoComida) ?? "Desayuno";
        var rangos = caloriasDia is > 0
            ? DiagnosticoNutricional.RangosParaComida(caloriasDia.Value, tipo)
            : ObtenerRangos(tipo);

        var kcal = Math.Round(lista.Sum(i => i.Calorias));
        var prot = Math.Round(lista.Sum(i => i.Proteinas), 1);
        var carb = Math.Round(lista.Sum(i => i.Carbohidratos), 1);
        var gras = Math.Round(lista.Sum(i => i.Grasas), 1);

        var resumen = new ResumenNutricionalDto
        {
            TipoComida = tipo,
            TotalGramos = Math.Round(lista.Sum(i => i.Gramos)),
            Calorias = Nutriente("Calorías", "kcal", kcal, rangos.Calorias),
            Proteinas = Nutriente("Proteínas", "g", prot, rangos.Proteinas),
            Carbohidratos = Nutriente("Carbohidratos", "g", carb, rangos.Carbohidratos),
            Grasas = Nutriente("Grasas", "g", gras, rangos.Grasas),
            Items = lista,
            RangosPersonalizados = caloriasDia is > 0,
            RangosOrigen = caloriasDia is > 0
                ? $"Rangos personalizados{(etiquetaEstudiante is null ? "" : " para " + etiquetaEstudiante)}: {Math.Round(caloriasDia.Value)} kcal/día"
                : "Rangos generales para un estudiante escolar (≈ 2000 kcal/día)"
        };

        // Proteína en la mitad superior del rango = "Excelente"
        if (resumen.Proteinas.Estado == "Optimo" && prot >= (rangos.Proteinas.Min + rangos.Proteinas.Max) / 2)
            resumen.Proteinas.Etiqueta = "Excelente";

        AsignarSemaforo(resumen, rangos);
        resumen.Recomendaciones = GenerarRecomendaciones(resumen, rangos, lista);
        return resumen;
    }

    private static NutrienteResumenDto Nutriente(string nombre, string unidad, double valor, Rango rango)
    {
        var estado = valor < rango.Min ? "Bajo" : valor > rango.Max ? "Alto" : "Optimo";
        var etiqueta = estado switch
        {
            "Bajo" => valor >= rango.Min * 0.8 ? "Aceptable" : "Bajo",
            "Alto" => valor <= rango.Max * 1.15 ? "Aceptable" : "Alto",
            _ => "Óptimo"
        };

        return new NutrienteResumenDto
        {
            Nombre = nombre,
            Unidad = unidad,
            Valor = valor,
            Minimo = rango.Min,
            Maximo = rango.Max,
            Porcentaje = rango.Max <= 0 ? 0 : (int)Math.Round(valor / rango.Max * 100),
            Estado = estado,
            Etiqueta = etiqueta
        };
    }

    private static void AsignarSemaforo(ResumenNutricionalDto r, RangosComida rangos)
    {
        if (r.Items.Count == 0)
        {
            r.Semaforo = "Rojo";
            r.SemaforoTitulo = "ROJO — Menú vacío";
            r.SemaforoDescripcion = "Agrega alimentos para calcular el resumen nutricional.";
            return;
        }

        var nutrientes = new[] { r.Calorias, r.Proteinas, r.Carbohidratos, r.Grasas };
        var fueraDeRango = nutrientes.Count(n => n.Estado != "Optimo");

        // Desviación grave: calorías muy fuera del rango o algún macro a menos de la mitad / más del 150 %.
        var grave = r.Calorias.Valor < rangos.Calorias.Min * 0.75
                 || r.Calorias.Valor > rangos.Calorias.Max * 1.15
                 || new[] { (r.Proteinas, rangos.Proteinas), (r.Carbohidratos, rangos.Carbohidratos), (r.Grasas, rangos.Grasas) }
                        .Any(x => x.Item1.Valor < x.Item2.Min * 0.5 || x.Item1.Valor > x.Item2.Max * 1.5);

        if (grave || fueraDeRango >= 3)
        {
            r.Semaforo = "Rojo";
            r.SemaforoTitulo = "ROJO — Fuera de rango";
            r.SemaforoDescripcion = "El menú se aleja de los rangos recomendados para este " + r.TipoComida.ToLower() + ". Ajusta las cantidades.";
        }
        else if (fueraDeRango > 0)
        {
            r.Semaforo = "Amarillo";
            r.SemaforoTitulo = "AMARILLO — Aceptable, revisar";
            r.SemaforoDescripcion = $"{fueraDeRango} nutriente(s) fuera del rango recomendado. Revisa las recomendaciones.";
        }
        else
        {
            r.Semaforo = "Verde";
            r.SemaforoTitulo = "VERDE — Menú Saludable y Balanceado";
            r.SemaforoDescripcion = "Cumple con todos los rangos nutricionales recomendados.";
        }
    }

    private static List<RecomendacionDto> GenerarRecomendaciones(ResumenNutricionalDto r, RangosComida rangos, List<MenuItemReadDto> items)
    {
        var lista = new List<RecomendacionDto>();
        if (items.Count == 0) return lista;

        // Calorías
        if (r.Calorias.Estado == "Alto")
            lista.Add(Alerta($"Calorías por encima del límite ({r.Calorias.Valor:0} de {rangos.Calorias.Max:0} kcal). Reduce la porción del alimento más calórico ({Mayor(items, i => i.Calorias)})."));
        else if (r.Calorias.Estado == "Bajo")
            lista.Add(Alerta($"Calorías por debajo del mínimo ({r.Calorias.Valor:0} de {rangos.Calorias.Min:0} kcal). Aumenta las porciones o añade un cereal integral o una fruta."));

        // Proteínas
        if (r.Proteinas.Estado == "Bajo")
            lista.Add(Alerta($"Proteínas por debajo del rango. Ajuste sugerido: +{Faltante(r.Proteinas):0.#} g (pollo, huevo, yogurt natural, lentejas o quinua)."));
        else if (r.Proteinas.Estado == "Alto")
            lista.Add(Alerta($"Proteínas por encima del rango. Reduce {Faltante(r.Proteinas):0.#} g de la fuente principal ({Mayor(items, i => i.Proteinas)})."));
        else if (r.Proteinas.Etiqueta == "Excelente")
            lista.Add(Exito("El aporte proteico es excelente para el perfil de estudiante activo."));

        // Carbohidratos
        if (r.Carbohidratos.Estado == "Bajo")
            lista.Add(Alerta($"Carbohidratos por debajo del rango. Ajuste sugerido: +{Faltante(r.Carbohidratos):0.#} g (arroz integral, avena, pan integral o fruta)."));
        else if (r.Carbohidratos.Estado == "Alto")
            lista.Add(Alerta($"Carbohidratos por encima del rango. Reduce {Faltante(r.Carbohidratos):0.#} g ({Mayor(items, i => i.Carbohidratos)})."));

        // Grasas
        if (r.Grasas.Estado == "Bajo")
            lista.Add(new RecomendacionDto { Tipo = "info", Texto = $"Añade palta o frutos secos para elevar las grasas saludables al rango óptimo (+{Faltante(r.Grasas):0.#} g)." });
        else if (r.Grasas.Estado == "Alto")
            lista.Add(Alerta($"Grasas por encima del rango. Reduce {Faltante(r.Grasas):0.#} g ({Mayor(items, i => i.Grasas)})."));

        // Variedad
        var categorias = items.Select(i => i.Categoria).Distinct().ToList();
        if (!categorias.Contains("Frutas") && !categorias.Contains("Verduras"))
            lista.Add(new RecomendacionDto { Tipo = "info", Texto = "Incluye al menos una fruta o verdura para aportar fibra, vitaminas y minerales." });

        foreach (var item in items.Where(i => i.EstadoPorcion != "Adecuado"))
            lista.Add(new RecomendacionDto { Tipo = "info", Texto = $"{item.Nombre}: {item.EstadoPorcion.ToLower()} respecto a la porción sugerida." });

        if (lista.All(x => x.Tipo != "alerta") && r.Semaforo == "Verde")
            lista.Insert(0, Exito($"El menú cumple los rangos recomendados para un(a) {r.TipoComida.ToLower()}."));

        return lista;
    }

    private static double Faltante(NutrienteResumenDto n) =>
        n.Estado == "Bajo" ? Math.Round(n.Minimo - n.Valor, 1) : n.Estado == "Alto" ? Math.Round(n.Valor - n.Maximo, 1) : 0;

    private static string Mayor(List<MenuItemReadDto> items, Func<MenuItemReadDto, double> selector) =>
        items.OrderByDescending(selector).First().Nombre;

    private static RecomendacionDto Alerta(string texto) => new() { Tipo = "alerta", Texto = texto };
    private static RecomendacionDto Exito(string texto) => new() { Tipo = "exito", Texto = texto };
}
