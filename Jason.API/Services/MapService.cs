using System.Text.Json;
using Jason.DataAccess.Repositories;
using Jason.Models.Constants;
using Jason.Models.Dtos;
using Jason.Models.Entities;
using Microsoft.Extensions.Caching.Memory;

namespace Jason.API.Services;

public interface IMapService
{
    Task<List<SourceLocationDto>> GetSourceLocationsAsync(CancellationToken cancellationToken = default);
}

// Ubica en el mapa el servidor de cada fuente con ip-api.com, un servicio gratuito que no pide clave.
// Se le manda el dominio de la fuente y responde país (en español), ciudad, latitud y longitud.
// Cada ubicación se guarda en cache un día: los servidores casi nunca se mueven y el servicio tiene límite por minuto.
public class MapService : IMapService
{
    private readonly ISourceRepository _sourceRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<MapService> _logger;

    public MapService(ISourceRepository sourceRepository, IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<MapService> logger)
    {
        _sourceRepository = sourceRepository;
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<SourceLocationDto>> GetSourceLocationsAsync(CancellationToken cancellationToken = default)
    {
        IEnumerable<Source> sources = await _sourceRepository.ReadAsync();
        List<SourceLocationDto> result = new();

        // Una a la vez: son pocas fuentes y casi todas salen de la cache
        foreach (Source source in sources.OrderBy(s => s.Name))
        {
            SourceLocationDto location = new()
            {
                SourceId = source.Id,
                Name = source.Name,
                Url = source.Url,
                Host = GetHost(source.Url),
                ImportedFrom = SourceOrigin.ImportedFrom(source.Description)
            };

            if (location.Host.Length > 0)
                await FillLocationAsync(location, cancellationToken);

            result.Add(location);
        }

        UnifyCountryNames(result);
        return result;
    }

    // El servicio a veces nombra distinto al mismo país ("Estados Unidos" y "Estados Unidos de América (los)"):
    // se deja el nombre más corto para cada código de país
    private static void UnifyCountryNames(List<SourceLocationDto> locations)
    {
        var shortest = locations
            .Where(l => l.CountryCode != null && l.Country != null)
            .GroupBy(l => l.CountryCode!)
            .ToDictionary(g => g.Key, g => g.Select(l => l.Country!).OrderBy(n => n.Length).First());

        foreach (SourceLocationDto location in locations.Where(l => l.CountryCode != null && shortest.ContainsKey(l.CountryCode)))
            location.Country = shortest[location.CountryCode!];
    }

    private async Task FillLocationAsync(SourceLocationDto location, CancellationToken cancellationToken)
    {
        string cacheKey = "geo:" + location.Host;
        if (!_cache.TryGetValue(cacheKey, out GeoResult? geo) || geo == null)
        {
            try
            {
                geo = await LookupAsync(location.Host, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException
                                              && !cancellationToken.IsCancellationRequested)
            {
                // Si el servicio no responde, la fuente queda sin ubicar y las demás siguen
                _logger.LogWarning(exception, "No se pudo ubicar {Host}", location.Host);
                return;
            }

            // Lo que no se encontró se guarda menos tiempo, por si fue algo pasajero
            _cache.Set(cacheKey, geo, geo.Found ? TimeSpan.FromHours(24) : TimeSpan.FromMinutes(10));
        }

        location.Found = geo.Found;
        location.Country = geo.Country;
        location.CountryCode = geo.CountryCode;
        location.City = geo.City;
        location.Latitude = geo.Latitude;
        location.Longitude = geo.Longitude;
    }

    private async Task<GeoResult> LookupAsync(string host, CancellationToken cancellationToken)
    {
        HttpClient client = _httpClientFactory.CreateClient("Geo");
        string url = "json/" + Uri.EscapeDataString(host) + "?fields=status,country,countryCode,city,lat,lon&lang=es";

        using HttpResponseMessage response = await client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        JsonElement root = document.RootElement;

        // El servicio responde status "fail" cuando no encuentra el dominio
        if (!root.TryGetProperty("status", out JsonElement status) || status.GetString() != "success")
            return new GeoResult();

        return new GeoResult
        {
            Found = true,
            Country = root.TryGetProperty("country", out JsonElement country) ? CleanCountry(country.GetString()) : null,
            CountryCode = root.TryGetProperty("countryCode", out JsonElement code) ? code.GetString() : null,
            City = root.TryGetProperty("city", out JsonElement city) ? city.GetString() : null,
            Latitude = root.GetProperty("lat").GetDouble(),
            Longitude = root.GetProperty("lon").GetDouble()
        };
    }

    // "Países Bajos (los)" -> "Países Bajos"
    private static string? CleanCountry(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        int parenthesis = name.IndexOf('(');
        return (parenthesis > 0 ? name[..parenthesis] : name).Trim();
    }

    // https://api.nasa.gov/planetary/apod?x=1 -> api.nasa.gov
    private static string GetHost(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? uri.Host : string.Empty;

    private class GeoResult
    {
        public bool Found { get; set; }
        public string? Country { get; set; }
        public string? CountryCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
    }
}
