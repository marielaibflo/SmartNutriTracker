using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Data;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Tests.Alimentos;

/// <summary>Equipo 3 – HU-14 a HU-17: catálogo de alimentos, menús y resumen nutricional.</summary>
public class AlimentosYMenusTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly AlimentoService _alimentos;
    private readonly MenuService _menus;

    public AlimentosYMenusTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _db.Database.EnsureCreated();
        _db.Alimentos.AddRange(AlimentosSemilla.Crear());
        _db.SaveChanges();
        var uow = new UnitOfWork(_db, new AlimentoRepository(_db), new MenuRepository(_db), new EvaluacionRepository(_db));
        _alimentos = new AlimentoService(uow, NullLogger<AlimentoService>.Instance);
        _menus = new MenuService(uow, NullLogger<MenuService>.Instance);
    }

    public void Dispose() { _db.Dispose(); _conexion.Dispose(); }

    private static AlimentoCreateDto Tarwi() => new()
    {
        Nombre = "Tarwi cocido", Categoria = "Legumbres", Calorias = 151, Proteinas = 17.3, Carbohidratos = 7.1, Grasas = 6.4,
        PorcionSugerida = 100, UnidadPorcion = "g"
    };

    private int Id(string nombre) => _db.Alimentos.First(a => a.Nombre == nombre).Id;

    [Fact]
    public async Task HU14_registra_alimento_conSemaforo()
    {
        var r = await _alimentos.CrearAsync(Tarwi(), "nutri");
        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal("Verde", r.Datos!.Semaforo);
        Assert.Equal(40, (await _alimentos.ListarTodosAsync()).Count);
    }

    [Fact]
    public async Task HU14_noPermiteNombreRepetido()
    {
        await _alimentos.CrearAsync(Tarwi(), "nutri");
        var r = await _alimentos.CrearAsync(Tarwi(), "nutri");
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task HU15_edita_y_elimina()
    {
        var creado = (await _alimentos.CrearAsync(Tarwi(), "nutri")).Datos!;
        var dto = Tarwi(); dto.Calorias = 450;
        var editado = await _alimentos.ActualizarAsync(creado.Id, dto, "nutri");
        Assert.True(editado.Exito);
        Assert.Equal("Rojo", editado.Datos!.Semaforo);
        Assert.True((await _alimentos.EliminarAsync(creado.Id, "nutri")).Exito);
        Assert.Null(await _alimentos.ObtenerAsync(creado.Id));
    }

    [Fact]
    public async Task HU15_noEliminaAlimentoUsadoEnMenus()
    {
        var huevo = Id("Huevo");
        await _menus.CrearAsync(new MenuCreateDto
        {
            Nombre = "Desayuno prueba", Fecha = DateTime.Today, TipoComida = "Desayuno",
            Items = new() { new MenuItemDto { AlimentoId = huevo, Cantidad = 1, Unidad = "unid" } }
        }, "nutri");
        var r = await _alimentos.EliminarAsync(huevo, "nutri");
        Assert.Equal(409, r.Codigo);
    }

    [Fact]
    public async Task HU16_crea_clona_y_elimina_menu()
    {
        var r = await _menus.CrearAsync(new MenuCreateDto
        {
            Nombre = "Almuerzo escolar", Fecha = DateTime.Today, TipoComida = "Almuerzo",
            Items = new()
            {
                new MenuItemDto { AlimentoId = Id("Pechuga de Pollo"), Cantidad = 120, Unidad = "g" },
                new MenuItemDto { AlimentoId = Id("Arroz Integral"), Cantidad = 150, Unidad = "g" }
            }
        }, "nutri");
        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(2, r.Datos!.Items.Count);
        var copia = await _menus.ClonarAsync(r.Datos.Id, "nutri");
        Assert.True(copia.Exito);
        Assert.NotEqual(r.Datos.Id, copia.Datos!.Id);
        Assert.True((await _menus.EliminarAsync(copia.Datos.Id, "nutri")).Exito);
    }

    [Fact]
    public async Task HU16_rechazaMenuSinAlimentosOConEstudianteInexistente()
    {
        // Las reglas del formulario (sin alimentos, repetidos, tipo de comida) las valida el DTO antes de llegar al servicio.
        var vacio = new MenuCreateDto { Nombre = "Vacío", Fecha = DateTime.Today, TipoComida = "Once" };
        var errores = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        Assert.False(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(vacio, new(vacio), errores, true));
        Assert.Contains(errores, e => e.ErrorMessage!.Contains("al menos un alimento"));
        Assert.Contains(errores, e => e.ErrorMessage!.Contains("tipo de comida"));
        Assert.False((await _menus.CrearAsync(new MenuCreateDto
        {
            Nombre = "Cena", Fecha = DateTime.Today, TipoComida = "Cena", PerfilEstudianteId = 9999,
            Items = new() { new MenuItemDto { AlimentoId = Id("Huevo"), Cantidad = 1, Unidad = "unid" } }
        }, "nutri")).Exito);
    }

    [Fact]
    public async Task HU17_resumen_sumaNutrientes_y_daSemaforo()
    {
        var r = await _menus.CalcularAsync(new CalcularMenuDto
        {
            TipoComida = "Almuerzo",
            Items = new()
            {
                new MenuItemDto { AlimentoId = Id("Pechuga de Pollo"), Cantidad = 150, Unidad = "g" },
                new MenuItemDto { AlimentoId = Id("Arroz Integral"), Cantidad = 200, Unidad = "g" },
                new MenuItemDto { AlimentoId = Id("Brócoli"), Cantidad = 100, Unidad = "g" }
            }
        });
        Assert.True(r.Exito, r.Mensaje);
        var s = r.Datos!;
        Assert.Equal(Math.Round(s.Items.Sum(i => i.Calorias)), Math.Round(s.Calorias.Valor));
        Assert.Contains(s.Semaforo, new[] { "Verde", "Amarillo", "Rojo" });

        var pobre = await _menus.CalcularAsync(new CalcularMenuDto
        {
            TipoComida = "Almuerzo",
            Items = new() { new MenuItemDto { AlimentoId = Id("Lechuga"), Cantidad = 50, Unidad = "g" } }
        });
        Assert.Equal("Rojo", pobre.Datos!.Semaforo);
    }
}
