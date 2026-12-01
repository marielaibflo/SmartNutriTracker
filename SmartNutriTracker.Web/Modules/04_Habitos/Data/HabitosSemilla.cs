using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Habitos.Models;

namespace SmartNutriTracker.Web.Modules.Habitos.Data;

/// <summary>
/// Datos de demostración: si la tabla está vacía, crea registros de los últimos 14 días para los estudiantes
/// de prueba (con una mejora gradual en la última semana) para que el historial y las tendencias se vean en la demo.
/// </summary>
public static class HabitosSemilla
{
    public static async Task SembrarAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.RegistrosHabitos.AnyAsync(ct)) return;
        var perfiles = await db.PerfilesEstudiantes.AsNoTracking().OrderBy(p => p.Id).Take(6).ToListAsync(ct);
        if (perfiles.Count == 0) return;

        var hoy = DateTime.Today;
        foreach (var p in perfiles)
        {
            var azar = new Random(p.Id * 97);
            for (var i = 13; i >= 1; i--)
            {
                if (azar.NextDouble() < 0.15) continue; // algunos días sin registro, como en la vida real
                var mejora = i <= 6 ? 1 : 0;           // la última semana mejora un poco
                db.RegistrosHabitos.Add(new RegistroHabito
                {
                    PerfilEstudianteId = p.Id,
                    Fecha = hoy.AddDays(-i),
                    VasosAgua = azar.Next(3, 7) + mejora * 2,
                    HorasSueno = 7 + azar.Next(0, 5) * 0.5 + mejora * 0.5,
                    MinutosActividad = azar.Next(2, 9) * 10 + mejora * 15,
                    TipoActividad = new[] { "Fútbol", "Caminata", "Educación física", "Bicicleta", "Baile" }[azar.Next(5)],
                    PorcionesFrutasVerduras = azar.Next(1, 5) + mejora,
                    Desayuno = azar.NextDouble() < 0.7 + mejora * 0.2,
                    HorasPantalla = 1.5 + azar.Next(0, 6) * 0.5 - mejora * 0.5,
                    BebidasAzucaradas = Math.Max(0, azar.Next(0, 3) - mejora),
                    ComidaRapida = azar.NextDouble() < 0.3 - mejora * 0.15,
                    RegistradoPor = "Estudiante",
                    FechaCreacion = hoy.AddDays(-i).AddHours(20)
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
