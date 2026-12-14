using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Jason.Models.Dtos;
using Jason.Web.Models;
using Jason.Web.Services;

namespace Jason.Web.Controllers;

public class HomeController : Controller
{
    // San José, Costa Rica: a donde llega el contenido
    private const double HomeLat = 9.93;
    private const double HomeLng = -84.08;

    private readonly IJasonApiClient _api;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IJasonApiClient api, ILogger<HomeController> logger)
    {
        _api = api;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        return View(await LoadMap());
    }

    // Datos para el globo pequeño. Si la API no responde, la página de inicio se muestra sin él (null)
    private async Task<HomeMapViewModel?> LoadMap()
    {
        try
        {
            IReadOnlyList<SourceLocationDto> locations = await _api.GetSourceLocationsAsync();
            List<SourceLocationDto> found = locations.Where(l => l.Found && l.Latitude != null && l.Longitude != null).ToList();
            if (found.Count == 0)
                return null;

            return new HomeMapViewModel
            {
                SourceCount = locations.Count,
                CountryCount = found.Where(l => l.CountryCode != null).Select(l => l.CountryCode).Distinct().Count(),
                TotalKm = (int)Math.Round(found.Sum(l => DistanceKm(l.Latitude!.Value, l.Longitude!.Value))),
                Points = found.Select(l => new HomeMapPoint
                {
                    Lat = l.Latitude!.Value,
                    Lng = l.Longitude!.Value,
                    Imported = l.ImportedFrom != null
                }).ToList()
            };
        }
        catch (Exception exception) when (exception is ApiClientException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "La página de inicio se mostró sin el globo");
            return null;
        }
    }

    // Distancia en línea recta hasta Costa Rica (fórmula del haversine)
    private static double DistanceKm(double lat, double lng)
    {
        double rad = Math.PI / 180;
        double dLat = (lat - HomeLat) * rad;
        double dLng = (lng - HomeLng) * rad;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(HomeLat * rad) * Math.Cos(lat * rad) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
