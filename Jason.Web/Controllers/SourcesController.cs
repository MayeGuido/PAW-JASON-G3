using System.Security.Claims;
using Jason.Web.Services;
using Jason.Models.Constants;
using Jason.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jason.Web.Controllers;

public class SourcesController : Controller
{
    private readonly IJasonApiClient _api;
    private readonly ILiveNotifier _live;
    private readonly ILogger<SourcesController> _logger;

    public SourcesController(IJasonApiClient api, ILiveNotifier live, ILogger<SourcesController> logger)
    {
        _api = api;
        _live = live;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        try
        {
            IReadOnlyList<SourceDto> sources = await _api.GetSourcesAsync();
            ViewBag.Places = await LoadPlaces();
            return View(sources);
        }
        catch (HttpRequestException ex)
        {
            // Error amigable en vez de una página 500
            _logger.LogError(ex, "No se pudo consultar la API de fuentes");
            ViewBag.Error = "No se pudo conectar con la API. Verifica que Jason.API esté corriendo y que la base de datos exista.";
            return View(Array.Empty<Jason.Models.Dtos.SourceDto>());
        }
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CreateSourceDto source, string? returnTo)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage));
            return BackAfterCreate(returnTo);
        }

        try
        {
            SourceDto created = await _api.CreateSourceAsync(source);

            // Todos los que tengan Jason abierto la ven llegar al momento
            SourceLocationDto? location = (await _live.SourcesAddedAsync(new[] { created.Name }, UserName()))
                .FirstOrDefault(l => l.SourceId == created.Id && l.Found);
            string? place = location is null ? null : SourcePlaces.Describe(location);

            // Se dice de una vez dónde está el servidor y se ofrece verla llegar al globo 3D
            TempData["Success"] = place is null
                ? "La fuente se agregó correctamente."
                : $"La fuente se agregó correctamente. Su servidor está en {place}.";
            TempData["NewSourceId"] = created.Id;
            TempData["NewSourceName"] = created.Name;
        }
        catch (ApiClientException exception)
        {
            TempData["Error"] = exception.Message;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(exception, "No se pudo agregar la fuente");
            TempData["Error"] = "No se pudo conectar con la API.";
        }

        return BackAfterCreate(returnTo);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id, string? name)
    {
        try
        {
            await _api.DeleteSourceAsync(id);
            await _live.SourceRemovedAsync(id, name ?? "", UserName());
            TempData["Success"] = "La fuente se eliminó correctamente.";
        }
        catch (ApiClientException exception)
        {
            TempData["Error"] = exception.Message;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(exception, "No se pudo eliminar la fuente {SourceId}", id);
            TempData["Error"] = "No se pudo conectar con la API.";
        }

        return RedirectToAction(nameof(Index));
    }

    private string UserName() => User.FindFirstValue(ClaimTypes.Name) ?? "El Admin";

    // Lugar del servidor de cada fuente ("Montreal, Canadá"). Si el mapa falla, la pantalla sigue sin esa línea
    private async Task<Dictionary<int, string>> LoadPlaces()
    {
        try
        {
            IReadOnlyList<SourceLocationDto> locations = await _api.GetSourceLocationsAsync();
            return SourcePlaces.ById(locations);
        }
        catch (Exception exception) when (exception is ApiClientException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "No se pudo consultar la ubicación de las fuentes");
            return new Dictionary<int, string>();
        }
    }

    // El formulario también está arriba de la pantalla de contenido: se vuelve a donde se usó
    private IActionResult BackAfterCreate(string? returnTo) =>
        returnTo == "content"
            ? RedirectToAction("Index", "Content")
            : RedirectToAction(nameof(Index));
}
