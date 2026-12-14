using Jason.Models.Constants;

namespace Jason.Tests;

// Marca de las fuentes importadas en la descripción (la tabla Sources no se cambia)
public class SourceOriginTests
{
    [Fact]
    public void Describe_ConDescripcion_PoneLaMarcaAntes()
    {
        Assert.Equal("Importada de Grupo 7. Memes del día", SourceOrigin.Describe("Grupo 7", "Memes del día"));
    }

    [Fact]
    public void Describe_SinGrupo_DiceOtroGrupo()
    {
        Assert.Equal("Importada de otro grupo", SourceOrigin.Describe(null, null));
    }

    [Theory]
    [InlineData("Importada de Grupo 7. Memes", "Grupo 7")]
    [InlineData("Importada de Grupo 7", "Grupo 7")]
    [InlineData("Noticias del espacio", null)]
    [InlineData(null, null)]
    public void ImportedFrom_LeeElGrupoDeLaDescripcion(string? description, string? expected)
    {
        Assert.Equal(expected, SourceOrigin.ImportedFrom(description));
    }

    [Fact]
    public void Describe_GrupoConPuntos_SeLeeCompleto()
    {
        var description = SourceOrigin.Describe("G.3 Web", "Libros");

        Assert.Equal("G3 Web", SourceOrigin.ImportedFrom(description));
    }

    [Fact]
    public void IdaYVuelta_ElGrupoSeRecuperaIgual()
    {
        Assert.Equal("Grupo 12", SourceOrigin.ImportedFrom(SourceOrigin.Describe("Grupo 12", "Libros")));
    }
}
