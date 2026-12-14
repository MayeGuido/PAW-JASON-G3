namespace Jason.Models.Dtos;

// Dónde está el servidor de una fuente, para dibujarla en el globo 3D
public class SourceLocationDto
{
    public int SourceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;

    // Dominio que se buscó (por ejemplo api.nasa.gov)
    public string Host { get; set; } = string.Empty;

    // Grupo del que vino la fuente al importar su archivo. Null = la agregó nuestro Admin
    public string? ImportedFrom { get; set; }

    // false si no se pudo ubicar: la fuente se lista pero no sale en el globo
    public bool Found { get; set; }

    public string? Country { get; set; }
    public string? CountryCode { get; set; }
    public string? City { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}
