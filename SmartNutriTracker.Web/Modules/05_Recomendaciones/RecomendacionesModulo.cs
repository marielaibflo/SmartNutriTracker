using SmartNutriTracker.Web.Modules.Recomendaciones;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

[assembly: HostingStartup(typeof(RecomendacionesModulo))]

namespace SmartNutriTracker.Web.Modules.Recomendaciones;

/// <summary>Equipo 5 – Recomendaciones inteligentes (HU-23 a HU-26). Se registra solo (IHostingStartup).</summary>
public class RecomendacionesModulo : IHostingStartup
{
    public const string RolesSalud = "Nutricionista,Médico,Admin";

    public void Configure(IWebHostBuilder builder) =>
        builder.ConfigureServices(s => s.AddScoped<IRecomendacionesService, RecomendacionesService>());
}
