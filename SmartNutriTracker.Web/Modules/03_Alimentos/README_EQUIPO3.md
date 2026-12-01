# Módulo 03 — Nutricionista: alimentos, evaluación, diagnóstico y menús (Equipo 3)

## Lógica acordada
1. El **Docente** registra la ficha del estudiante (Módulo 02, Equipo 2).
2. El **Nutricionista** atiende al estudiante y llena la **evaluación**: medidas y cuestionario de hábitos.
3. El sistema **propone un diagnóstico** (IMC para la edad, OMS) y un requerimiento diario. El nutricionista lo revisa y lo **confirma**.
4. Con ese diagnóstico, el asistente arma **menús adaptados**: los rangos y el semáforo se calculan para ese estudiante.
5. El **Estudiante** solo **ve** "Mi nutrición": su diagnóstico, sus hábitos, sus indicaciones y sus menús. No puede modificar sus hábitos; sus datos personales los edita en el Módulo 02.

## Cómo probar
| Rol | Correo | Contraseña |
|---|---|---|
| Nutricionista | `equipo3.nutri@innovare.edu.bo` | `Innovare2026*` |
| Estudiante (con evaluación y menús) | `equipo2.est@innovare.edu.bo` | `Innovare2026*` |

Al arrancar por primera vez se cargan 39 alimentos, 4 menús para Valeria y 4 evaluaciones de ejemplo sobre los estudiantes del Equipo 2 (3 confirmadas y 1 en borrador). Joaquín y Sebastián quedan sin evaluar para probar el flujo.

## Pantallas
| Pantalla | Ruta | Rol |
|---|---|---|
| Catálogo de alimentos (HU-14, HU-15) | `/Modules/03_Alimentos` | Nutricionista, Admin |
| Estudiantes y diagnóstico | `/Modules/03_Alimentos/Estudiantes` | Nutricionista, Admin |
| Evaluación (medidas, hábitos, diagnóstico) | `/Modules/03_Alimentos/Estudiantes/Evaluar?perfilId=` | Nutricionista, Admin |
| Ficha nutricional | `/Modules/03_Alimentos/Estudiantes/Ficha/{perfilId}` | Nutricionista, Admin |
| Menús diarios y asistente de 4 pasos (HU-16, HU-17) | `/Modules/03_Alimentos/Menus`, `.../Menus/Crear?perfilId=` | Nutricionista, Admin |
| Detalle del menú | `/Modules/03_Alimentos/Menus/Detalle/{id}` | Nutricionista, Admin; el estudiante solo sus menús |
| **Mi nutrición** (solo lectura) | `/Modules/03_Alimentos/MiNutricion` | Estudiante |

## API (Swagger)
- `/api/alimentos` y `/api/menus`: CRUD, cálculo del resumen (`POST /api/menus/calcular` acepta `perfilEstudianteId`) y clonado.
- `/api/evaluaciones`: estudiantes, historial, `calcular` (vista previa), crear, editar borrador, confirmar y eliminar borrador. Solo Nutricionista o Admin.
- `/api/nutricion/mi-resumen` (Estudiante, solo lo suyo) y `/api/nutricion/estudiantes/{perfilId}` (Nutricionista, Docente, Admin). El Equipo 2 puede usarlas para mostrar la nutrición dentro del perfil.

## Reglas del diagnóstico (`Services/DiagnosticoNutricional.cs`)
- **IMC para la edad, OMS 2007 (5–19 años)**: z < −3 delgadez severa · z < −2 delgadez · normal · z > +1 sobrepeso · z > +2 obesidad. Las tablas LMS están en `Services/TablasOms.cs` y fueron verificadas contra los valores publicados por la OMS. Desde los 19 años se usan los cortes de adulto.
- **Hábitos** (puntaje 0–100):
  - al menos 5 porciones de frutas y verduras al día;
  - 60 minutos de actividad física al día;
  - 6 o más vasos de agua;
  - sueño de 9–12 h (6–12 años) o de 8–10 h (13–18 años);
  - 2 horas o menos de pantalla;
  - desayuno diario;
  - bebidas azucaradas y comida rápida solo ocasionales.
- **Requerimiento diario**: ecuación de Schofield (FAO/OMS) multiplicada por el factor de actividad (1,40 / 1,55 / 1,75 / 1,95).
  - Con sobrepeso u obesidad se usa el peso ajustado: peso de referencia OMS más el 25 % del exceso.
  - Ajuste según el estado: delgadez +10 % (severa +15 %), sobrepeso −5 %, obesidad −10 %.
  - Es una estimación de referencia y el nutricionista puede cambiarla.
- **Menús adaptados**: el día se reparte en desayuno 25 %, almuerzo 35 %, merienda 15 % y cena 25 %. Para cada comida:
  - calorías: ±10 % de su parte;
  - proteínas: 12–20 % de esas calorías;
  - carbohidratos: 45–60 %;
  - grasas: 25–35 %.

## Integración con el Equipo 2
- Los menús y las evaluaciones se enlazan a `PerfilesEstudiantes.Id`, así que funcionan también con estudiantes sin cuenta.
- Al **confirmar** una evaluación (si está marcada la casilla), el peso y la talla se guardan en la ficha y se agregan como medición en su historial.
- **Sugerencias para el Equipo 2:**
  1. Clasificar el IMC con la referencia OMS para la edad en lugar de los cortes de adulto.
  2. Según la lógica acordada, el estudiante debería editar sus **datos personales** (y la foto y el teléfono, que aún no existen), no su peso ni su talla.

## Base de datos en la nube (Azure SQL)
`Program.cs` lee `BaseDeDatos:Proveedor` de `appsettings.json`: con `"Sqlite"` (el valor por defecto) se usa la base local, y con `"SqlServer"` se usa Azure.
1. En portal.azure.com: **SQL Database → Create**, aplica la oferta gratuita ("Apply offer") y crea un servidor con usuario y contraseña de SQL.
2. En el servidor, **Networking**: permite el acceso público y agrega una regla de firewall `0.0.0.0 – 255.255.255.255` para que todos se conecten desde sus casas.
3. Copia la cadena "ADO.NET" del portal en `ConnectionStrings:SqlServerConnection`, con la contraseña real y `Connection Timeout=60`.
4. Cambia `"Proveedor": "SqlServer"` y ejecuta. La primera vez se crean todas las tablas y los datos de ejemplo.

En el plan gratuito, la base se pausa cuando no se usa, así que la primera conexión del día puede tardar hasta un minuto. Si la contraseña queda en un repositorio público, cualquiera puede entrar a la base.

## Prácticas de Programación Web II aplicadas
- Data Annotations y `IValidatableObject` (Actividad 2 / P-24).
- Relaciones EF Core 1-N y N-N.
- Repositorio genérico y middleware de excepciones (P-23).
- Unit of Work, repositorios especializados y DTOs (P-25).
- `PagedList` y mapeo entidad ↔ DTO (P-26).
- JWT y `[Authorize(Roles)]` (P-27 / Actividad 3).

## Archivos fuera de `Modules/03_Alimentos` que se modificaron
- `Program.cs`: el selector de base de datos (SQLite o Azure SQL).
- `appsettings.json`: la sección `BaseDeDatos` y la plantilla de conexión de Azure.
- `Pages/Shared/_Layout.cshtml`: un enlace "Mi nutrición" para el rol Estudiante.
