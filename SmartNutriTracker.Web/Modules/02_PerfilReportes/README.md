# Módulo 02 · Perfil y Reportes (Equipo 2) — HU-08 a HU-12

Todo el código vive en esta carpeta; no se modificó `Core/`, `Program.cs`, el layout ni otros módulos.

| HU | Qué hace | Página Razor | Rol | API (JWT) |
|----|----------|--------------|-----|-----------|
| HU-08 | Registro de estudiantes (crea ficha + 1ª medición; cuenta de acceso opcional) | `/Modules/02_PerfilReportes/Registro` | Docente, Admin | `POST /api/perfil-reportes/estudiantes` |
| HU-09 | Perfil: datos personales, IMC, objetivo, historial | `/Modules/02_PerfilReportes/Perfil/{id?}` | Todos (estudiante: solo el suyo) | `GET /api/perfil-reportes/mi-perfil`, `GET .../estudiantes/{id}` |
| HU-10 | Editar peso, talla y objetivo (genera nueva medición) | `/Modules/02_PerfilReportes/Editar/{id?}` | Estudiante (suyo); Docente/Admin | `PUT /api/perfil-reportes/mi-perfil` |
| HU-11 | Reporte nutricional semanal + CSV | `/Modules/02_PerfilReportes/ReporteSemanal` | Nutricionista, Docente, Admin | `GET /api/perfil-reportes/reporte-semanal?semana=` |
| HU-12 | Dashboard docente (KPIs, distribución IMC, cursos, alertas) | `/Modules/02_PerfilReportes/Dashboard` | Docente, Admin | `GET /api/perfil-reportes/dashboard` |

## Tablas nuevas
`PerfilesEstudiantes` y `MedicionesAntropometricas` (declaradas en `AppDbContext.PerfilReportes.cs`).
Si ya existía `SmartNutriTracker.db`, `Services/PerfilReportesSchema.cs` crea las tablas faltantes automáticamente (SQLite).
Con SQL Server, borra/recrea la base para que `EnsureCreated` incluya las tablas nuevas.

## Cuentas por rol (Equipo 2) — contraseña `Innovare2026*`

| Rol | Correo | Qué puede probar |
|-----|--------|------------------|
| Docente | `equipo2.docente@innovare.edu.bo` | HU-08 Registro, HU-11 Reporte, HU-12 Dashboard, ver/editar perfiles de sus estudiantes |
| Estudiante | `equipo2.est@innovare.edu.bo` | HU-09 Ver mi perfil, HU-10 Editar mi perfil (ficha de Valeria Choque) |
| Nutricionista | `equipo2.nutri@innovare.edu.bo` | HU-11 Reporte semanal de todos los estudiantes, ver perfiles |

`Services/PerfilReportesSeed.cs` crea estas cuentas y 6 estudiantes de prueba con historial semanal
(incluye casos de bajo peso, sobrepeso, obesidad y medición desactualizada para las alertas).
Se ejecuta en cada arranque desde `Program.cs` y solo inserta lo que falta. En el Login hay botones
de acceso rápido "Equipo 2 · Perfil y Reportes (por rol)".

## Navegación
El sidebar muestra el módulo 02 a Docente, Admin, Estudiante y Nutricionista; cada uno ve solo las tarjetas de su rol.
