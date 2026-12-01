using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Tests.Autenticacion;

/// <summary>Equipo 1 – política de contraseñas.</summary>
public class PoliticaPasswordTests
{
    [Theory]
    [InlineData("Corta1")]            // menos de 8
    [InlineData("sinmayuscula1")]
    [InlineData("SINMINUSCULA1")]
    [InlineData("SinNumeroAqui")]
    [InlineData("Password1")]         // demasiado común
    [InlineData(null)]
    public void Rechaza(string? clave) => Assert.NotNull(PoliticaPassword.Validar(clave));

    [Fact]
    public void Rechaza_siContieneElCorreo() =>
        Assert.Contains("correo", PoliticaPassword.Validar("Mariela2026x", "mariela@innovare.edu.bo"));

    [Theory]
    [InlineData("Quinua#Roja77")]
    [InlineData("MiPerroCody9")]
    public void Acepta(string clave) => Assert.Null(PoliticaPassword.Validar(clave, "lucia@innovare.edu.bo"));
}
