using System.Net;
using System.Text.Json;

namespace SmartNutriTracker.Web.Modules.Alimentos.Middlewares;

/// <summary>
/// Manejo global de excepciones (Práctica 23) aplicado solo a /api/alimentos y /api/menus,
/// para no afectar las rutas de los demás equipos. Devuelve un JSON limpio con código 500.
/// </summary>
public class AlimentosExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AlimentosExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public AlimentosExceptionMiddleware(RequestDelegate next, ILogger<AlimentosExceptionMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[EQUIPO 3] Error no controlado en {Ruta}", context.Request.Path);
            if (context.Response.HasStarted) throw;

            context.Response.Clear();
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

            var respuesta = new
            {
                statusCode = 500,
                mensaje = "Ocurrió un error interno en el servidor.",
                detalle = _env.IsDevelopment() ? ex.Message : null
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(respuesta));
        }
    }
}
