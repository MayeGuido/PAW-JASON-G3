using Jason.Models.Dtos;
using Jason.Models.Exchange;
using Jason.Web.Models;
using Jason.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jason.Web.Controllers;

// Elemento sorpresa: globo 3D con el lugar del mundo de donde viene cada fuente
public class MapController : Controller
{
    // Fichas que se muestran al hacer clic en una fuente
    private const int ItemsPerSource = 4;

    private readonly IJasonApiClient _api;
    private readonly ILogger<MapController> _logger;

    public MapController(IJasonApiClient api, ILogger<MapController> logger)
    {
        _api = api;
        _logger = logger;
    }

    // source: fuente que se abre de una vez (desde Contenido o Fuentes). nueva: se acaba de agregar
    public async Task<IActionResult> Index(int? source, bool nueva = false)
    {
        MapViewModel model = new();
        model.FocusSourceId = source;
        model.IsNew = nueva && source != null;

        try
        {
            IReadOnlyList<SourceLocationDto> locations = await _api.GetSourceLocationsAsync();
            List<ExportSource> feedSources = await LoadFeedSources();

            foreach (SourceLocationDto location in locations)
            {
                // El feed usa la misma URL de la fuente; si no coincide se busca por nombre
                ExportSource? feed = feedSources.FirstOrDefault(s => s.Url == location.Url)
                    ?? feedSources.FirstOrDefault(s => string.Equals(s.Name, location.Name, StringComparison.OrdinalIgnoreCase));

                model.Points.Add(new MapPointViewModel
                {
                    SourceId = location.SourceId,
                    Name = location.Name,
                    Host = location.Host,
                    Found = location.Found,
                    Country = location.Country,
                    CountryCode = location.CountryCode,
                    City = location.City,
                    Latitude = location.Latitude,
                    Longitude = location.Longitude,
                    Category = feed?.Category,
                    ImportedFrom = location.ImportedFrom,
                    ItemCount = feed?.Items.Count ?? 0,
                    Items = (feed?.Items ?? new List<ExportItem>())
                        .OrderByDescending(i => i.CreatedAt)
                        .Take(ItemsPerSource)
                        .Select(i => new MapItemViewModel
                        {
                            Title = i.Title,
                            Url = i.Url,
                            MediaType = i.MediaType,
                            Thumbnail = i.Thumbnail,
                            CreatedAt = i.CreatedAt
                        })
                        .ToList()
                });
            }
        }
        catch (ApiClientException exception)
        {
            model.Error = exception.Message;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(exception, "No se pudo cargar el mapa");
            model.Error = "No se pudo conectar con la API. Verifica que Jason.API esté corriendo.";
        }

        return View(model);
    }

    // Si el feed falla el globo igual se muestra, solo que sin fichas
    private async Task<List<ExportSource>> LoadFeedSources()
    {
        try
        {
            DashboardExport feed = await _api.GetFeedAsync();
            return feed.Sources;
        }
        catch (Exception exception) when (exception is ApiClientException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "El mapa se mostró sin las fichas del feed");
            return new List<ExportSource>();
        }
    }
}
