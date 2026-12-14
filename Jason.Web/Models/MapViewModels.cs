namespace Jason.Web.Models;

// Pantalla del globo 3D: cada fuente con su ubicación y sus fichas más recientes
public class MapViewModel
{
    public List<MapPointViewModel> Points { get; set; } = new();
    public string? Error { get; set; }

    // Fuente que se debe mostrar al abrir (viene de Contenido o de Fuentes)
    public int? FocusSourceId { get; set; }

    // La fuente se acaba de agregar: el globo la muestra con una animación
    public bool IsNew { get; set; }

    public int LocatedCount => Points.Count(p => p.Found);
    public int ImportedCount => Points.Count(p => p.ImportedFrom != null);
    public int CountryCount => Points.Where(p => p.Found && p.CountryCode != null).Select(p => p.CountryCode).Distinct().Count();
}

public class MapPointViewModel
{
    public int SourceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public bool Found { get; set; }
    public string? Country { get; set; }
    public string? CountryCode { get; set; }
    public string? City { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Category { get; set; }

    // Grupo del que vino al importar su archivo. Null = la agregó nuestro Admin
    public string? ImportedFrom { get; set; }

    // Cuántas fichas trae la fuente ahora mismo
    public int ItemCount { get; set; }
    public List<MapItemViewModel> Items { get; set; } = new();
}

public class MapItemViewModel
{
    public string Title { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string MediaType { get; set; } = string.Empty;
    public string? Thumbnail { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Globo pequeño de la página de inicio
public class HomeMapViewModel
{
    public List<HomeMapPoint> Points { get; set; } = new();
    public int SourceCount { get; set; }
    public int CountryCount { get; set; }

    // Suma de lo que viaja la información desde cada servidor hasta Costa Rica
    public int TotalKm { get; set; }
}

public class HomeMapPoint
{
    public double Lat { get; set; }
    public double Lng { get; set; }
    public bool Imported { get; set; }
}
