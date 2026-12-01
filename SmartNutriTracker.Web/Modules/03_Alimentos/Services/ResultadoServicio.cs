namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>
/// Resultado de una operación de servicio. El controlador lo traduce a un código HTTP
/// (200/201/204, 400 validación, 404 no encontrado, 409 conflicto).
/// </summary>
public class ResultadoServicio<T>
{
    public bool Exito { get; private init; }
    public T? Datos { get; private init; }
    public int Codigo { get; private init; } = 200;
    public string Mensaje { get; private init; } = string.Empty;
    public Dictionary<string, string[]> Errores { get; private init; } = new();

    public static ResultadoServicio<T> Ok(T datos, string mensaje = "") => new() { Exito = true, Datos = datos, Mensaje = mensaje };
    public static ResultadoServicio<T> NoEncontrado(string mensaje) => new() { Codigo = 404, Mensaje = mensaje };
    public static ResultadoServicio<T> Conflicto(string mensaje) => new() { Codigo = 409, Mensaje = mensaje };

    public static ResultadoServicio<T> Invalido(string campo, string mensaje) => new()
    {
        Codigo = 400,
        Mensaje = mensaje,
        Errores = new Dictionary<string, string[]> { [campo] = new[] { mensaje } }
    };
}
