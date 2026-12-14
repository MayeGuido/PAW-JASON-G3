using Jason.Models.Dtos;

namespace Jason.Web.Services;

// Texto del lugar de una fuente ("Montreal, Canadá") para las pantallas de Contenido, Fuentes y el aviso al agregar
public static class SourcePlaces
{
    public static string Describe(SourceLocationDto location) =>
        string.Join(", ", new[] { location.City, location.Country }.Where(t => !string.IsNullOrWhiteSpace(t)));

    // Solo las fuentes ubicadas, por id de fuente
    public static Dictionary<int, string> ById(IEnumerable<SourceLocationDto> locations) =>
        locations.Where(l => l.Found).ToDictionary(l => l.SourceId, Describe);
}
