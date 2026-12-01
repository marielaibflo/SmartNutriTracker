using System.Diagnostics;
using SmartNutriTracker.Web.Modules.Notificaciones.Models;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Logs;

/// <summary>
/// HU-29: middleware global. Registra cada llamada a la API REST (método, ruta, código, duración y usuario)
/// y cualquier respuesta 5xx o excepción no controlada de todo el sistema, con su TraceId.
/// </summary>
public class RegistroPeticionesMiddleware
{
    private readonly RequestDelegate _next;
    private readonly LogsCola _cola;

    public RegistroPeticionesMiddleware(RequestDelegate next, LogsCola cola)
    {
        _next = next;
        _cola = cola;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        var ruta = ctx.Request.Path.Value ?? "";
        var esApi = ruta.StartsWith("/api", StringComparison.OrdinalIgnoreCase);
        var reloj = Stopwatch.StartNew();
        try
        {
            await _next(ctx);
        }
        catch (Exception ex)
        {
            Registrar(ctx, ruta, 500, reloj.ElapsedMilliseconds, "Error", $"Excepción no controlada en {ctx.Request.Method} {ruta}", ex);
            throw;
        }

        var codigo = ctx.Response.StatusCode;
        if (codigo >= 500)
            Registrar(ctx, ruta, codigo, reloj.ElapsedMilliseconds, "Error", $"{ctx.Request.Method} {ruta} respondió {codigo}", null);
        else if (esApi && !ruta.StartsWith("/api/notificaciones/resumen", StringComparison.OrdinalIgnoreCase))
            Registrar(ctx, ruta, codigo, reloj.ElapsedMilliseconds, codigo >= 400 ? "Warning" : "Information",
                $"API {ctx.Request.Method} {ruta} → {codigo}", null);
    }

    private void Registrar(HttpContext ctx, string ruta, int codigo, long ms, string nivel, string mensaje, Exception? ex)
    {
        _cola.Agregar(new LogSistema
        {
            Fecha = DateTime.Now,
            Nivel = nivel,
            Categoria = "HTTP",
            Mensaje = mensaje,
            Metodo = ctx.Request.Method,
            Ruta = ruta + ctx.Request.QueryString.Value,
            CodigoEstado = codigo,
            DuracionMs = (int)Math.Min(ms, int.MaxValue),
            Usuario = ctx.User.Identity?.IsAuthenticated == true ? ctx.User.Identity.Name : null,
            TraceId = ctx.TraceIdentifier,
            Excepcion = ex == null ? null : ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.StackTrace
        });
    }
}
