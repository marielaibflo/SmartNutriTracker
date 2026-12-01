using SmartNutriTracker.Web.Modules.Habitos;
using SmartNutriTracker.Web.Modules.Habitos.Data;
using SmartNutriTracker.Web.Modules.Habitos.Services;

[assembly: HostingStartup(typeof(HabitosModulo))]

namespace SmartNutriTracker.Web.Modules.Habitos;

/// <summary>
/// Equipo 4 – Registro de Hábitos (HU-19 a HU-22). Se registra solo (IHostingStartup), sin tocar Program.cs.
/// </summary>
public class HabitosModulo : IHostingStartup
{
    /// <summary>Roles del personal de salud: ven a todos los estudiantes, corrigen registros y asignan metas.</summary>
    public const string RolesSalud = "Nutricionista,Médico,Admin";

    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddScoped<IHabitosService, HabitosService>();
            services.AddHostedService<HabitosDbSetup>();
        });
    }
}
