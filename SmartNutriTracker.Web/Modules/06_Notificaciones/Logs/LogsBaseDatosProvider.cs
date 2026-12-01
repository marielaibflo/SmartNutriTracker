using SmartNutriTracker.Web.Modules.Notificaciones.Models;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Logs;

/// <summary>
/// HU-29: proveedor de ILogger que envía a la base todas las advertencias y errores de cualquier módulo
/// (ILogger de los 6 equipos), con la ruta y el usuario de la petición en curso.
/// </summary>
public sealed class LogsBaseDatosProvider : ILoggerProvider
{
    private readonly LogsCola _cola;
    private readonly IHttpContextAccessor _http;

    public LogsBaseDatosProvider(LogsCola cola, IHttpContextAccessor http)
    {
        _cola = cola;
        _http = http;
    }

    public ILogger CreateLogger(string categoria) => new Registrador(categoria, _cola, _http);

    public void Dispose() { }

    private sealed class Registrador : ILogger
    {
        private readonly string _categoria;
        private readonly LogsCola _cola;
        private readonly IHttpContextAccessor _http;

        public Registrador(string categoria, LogsCola cola, IHttpContextAccessor http)
        {
            _categoria = categoria;
            _cola = cola;
            _http = http;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel nivel) => nivel >= LogLevel.Warning && nivel != LogLevel.None && !LogsCola.Escribiendo.Value;

        public void Log<TState>(LogLevel nivel, EventId eventId, TState state, Exception? ex, Func<TState, Exception?, string> formato)
        {
            if (!IsEnabled(nivel)) return;
            var ctx = _http.HttpContext;
            _cola.Agregar(new LogSistema
            {
                Fecha = DateTime.Now,
                Nivel = nivel.ToString(),
                Categoria = _categoria,
                Mensaje = formato(state, ex),
                Metodo = ctx?.Request.Method,
                Ruta = ctx?.Request.Path.Value,
                Usuario = ctx?.User.Identity?.IsAuthenticated == true ? ctx.User.Identity.Name : null,
                TraceId = ctx?.TraceIdentifier,
                Excepcion = ex == null ? null : ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.StackTrace
            });
        }
    }
}
