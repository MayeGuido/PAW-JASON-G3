using Jason.Models.Dtos;
using Jason.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Jason.Web.Services;

public interface ILiveNotifier
{
    // Avisa que llegaron fuentes nuevas y devuelve su ubicación para usarla también en el mensaje de la pantalla
    Task<IReadOnlyList<SourceLocationDto>> SourcesAddedAsync(IEnumerable<string> names, string by);

    Task SourceRemovedAsync(int sourceId, string name, string by);
}

// Manda a todos los navegadores conectados lo que cambió en las fuentes,
// para que el globo y los avisos se actualicen sin recargar la página
public class LiveNotifier : ILiveNotifier
{
    private readonly IHubContext<LiveHub> _hub;
    private readonly IJasonApiClient _api;
    private readonly ILogger<LiveNotifier> _logger;

    public LiveNotifier(IHubContext<LiveHub> hub, IJasonApiClient api, ILogger<LiveNotifier> logger)
    {
        _hub = hub;
        _api = api;
        _logger = logger;
    }

    public async Task<IReadOnlyList<SourceLocationDto>> SourcesAddedAsync(IEnumerable<string> names, string by)
    {
        var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        if (wanted.Count == 0)
            return Array.Empty<SourceLocationDto>();

        // Si no se pueden ubicar, el aviso igual sale, solo que sin punto en el globo
        List<SourceLocationDto> sources;
        try
        {
            sources = (await _api.GetSourceLocationsAsync()).Where(s => wanted.Contains(s.Name)).ToList();
        }
        catch (Exception exception) when (exception is ApiClientException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(exception, "No se pudo ubicar las fuentes nuevas para el aviso en vivo");
            sources = wanted.Select(name => new SourceLocationDto { Name = name }).ToList();
        }

        await SendAsync("sourcesAdded", new { by, sources });
        return sources;
    }

    public Task SourceRemovedAsync(int sourceId, string name, string by) =>
        SendAsync("sourceRemoved", new { by, sourceId, name });

    // Un aviso que no se pudo mandar no debe dañar lo que el usuario acaba de hacer
    private async Task SendAsync(string message, object data)
    {
        try
        {
            await _hub.Clients.All.SendAsync(message, data);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "No se pudo mandar el aviso en vivo {Message}", message);
        }
    }
}
