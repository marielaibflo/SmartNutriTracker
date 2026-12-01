using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Services;

/// <summary>
/// El núcleo crea la base con EnsureCreated, que NO agrega tablas nuevas a una base SQLite ya existente.
/// Este asegurador crea las tablas del módulo 02 si faltan, sin tocar Program.cs ni Core/.
/// En una base nueva no hace nada (EnsureCreated ya las creó desde el modelo).
/// </summary>
public static class PerfilReportesSchema
{
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static bool _listo;

    private static readonly string[] ScriptsSqlite =
    {
        @"CREATE TABLE IF NOT EXISTS ""PerfilesEstudiantes"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PerfilesEstudiantes"" PRIMARY KEY AUTOINCREMENT,
            ""UsuarioId"" INTEGER NULL,
            ""NombreCompleto"" TEXT NOT NULL,
            ""Documento"" TEXT NULL,
            ""Curso"" TEXT NOT NULL,
            ""FechaNacimiento"" TEXT NOT NULL,
            ""Sexo"" TEXT NOT NULL,
            ""PesoKg"" REAL NOT NULL,
            ""TallaCm"" REAL NOT NULL,
            ""Objetivo"" TEXT NOT NULL,
            ""Observaciones"" TEXT NULL,
            ""RegistradoPorId"" INTEGER NOT NULL,
            ""FechaRegistro"" TEXT NOT NULL,
            ""FechaActualizacion"" TEXT NOT NULL
        )",
        @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PerfilesEstudiantes_UsuarioId"" ON ""PerfilesEstudiantes"" (""UsuarioId"")",
        @"CREATE TABLE IF NOT EXISTS ""MedicionesAntropometricas"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MedicionesAntropometricas"" PRIMARY KEY AUTOINCREMENT,
            ""PerfilEstudianteId"" INTEGER NOT NULL,
            ""FechaMedicion"" TEXT NOT NULL,
            ""PesoKg"" REAL NOT NULL,
            ""TallaCm"" REAL NOT NULL,
            ""Imc"" REAL NOT NULL,
            ""Clasificacion"" TEXT NOT NULL,
            ""Nota"" TEXT NULL,
            ""RegistradoPorId"" INTEGER NULL,
            CONSTRAINT ""FK_MedicionesAntropometricas_PerfilesEstudiantes_PerfilEstudianteId""
                FOREIGN KEY (""PerfilEstudianteId"") REFERENCES ""PerfilesEstudiantes"" (""Id"") ON DELETE CASCADE
        )",
        @"CREATE INDEX IF NOT EXISTS ""IX_MedicionesAntropometricas_PerfilEstudianteId_FechaMedicion"" ON ""MedicionesAntropometricas"" (""PerfilEstudianteId"", ""FechaMedicion"")"
    };

    public static async Task AsegurarAsync(AppDbContext db)
    {
        if (_listo) return;

        await Candado.WaitAsync();
        try
        {
            if (_listo) return;

            if (db.Database.IsSqlite())
            {
                foreach (var sql in ScriptsSqlite)
                {
                    await db.Database.ExecuteSqlRawAsync(sql);
                }
            }

            _listo = true;
        }
        finally
        {
            Candado.Release();
        }
    }
}
