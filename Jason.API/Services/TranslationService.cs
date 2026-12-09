using System.Text.Json;
using Jason.API.Exceptions;
using Microsoft.Extensions.Caching.Memory;

namespace Jason.API.Services;

public interface ITranslationService
{
    Task<List<string>> ToSpanishAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default);
}

// Traduce al español con MyMemory, un traductor gratuito que no pide clave.
// Cada traducción se guarda en cache para no repetirla ni gastar el límite diario.
public class TranslationService : ITranslationService
{
    // El traductor acepta hasta 500 caracteres por petición
    private const int MaxLength = 500;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TranslationService> _logger;

    public TranslationService(IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<TranslationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<string>> ToSpanishAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
    {
        // Pocas peticiones a la vez para no saturar el servicio gratuito
        using SemaphoreSlim slots = new(4);
        int failures = 0;

        string[] results = await Task.WhenAll(texts.Select(async text =>
        {
            await slots.WaitAsync(cancellationToken);
            try
            {
                return await TranslateAsync(text, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException
                                              && !cancellationToken.IsCancellationRequested)
            {
                // Si un texto falla se deja en su idioma original y los demás siguen
                _logger.LogWarning(exception, "No se pudo traducir un texto");
                Interlocked.Increment(ref failures);
                return text;
            }
            finally
            {
                slots.Release();
            }
        }));

        if (failures > 0 && failures == texts.Count)
            throw ApiException.Unavailable("No se pudo contactar al traductor. Revisa el internet e intenta de nuevo.");

        return results.ToList();
    }

    private async Task<string> TranslateAsync(string text, CancellationToken cancellationToken)
    {
        string clean = (text ?? string.Empty).Trim();
        if (clean.Length == 0)
            return string.Empty;
        if (clean.Length > MaxLength)
            clean = clean[..MaxLength];

        string cacheKey = "es:" + clean;
        if (_cache.TryGetValue(cacheKey, out string? saved) && saved != null)
            return saved;

        HttpClient client = _httpClientFactory.CreateClient("Translate");
        string url = "get?langpair=Autodetect%7Ces&q=" + Uri.EscapeDataString(clean);

        using HttpResponseMessage response = await client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        JsonElement root = document.RootElement;

        string status = root.TryGetProperty("responseStatus", out JsonElement code) ? code.ToString() : "200";
        string translated = root.GetProperty("responseData").GetProperty("translatedText").GetString() ?? string.Empty;

        if (status == "429")
            throw ApiException.Unavailable("Se alcanzó el límite diario del traductor gratuito. Intenta de nuevo mañana.");

        // Cuando el texto ya está en español el servicio responde un aviso: se deja como estaba
        string result = status != "200" || translated.Length == 0 ? clean : translated;

        _cache.Set(cacheKey, result, TimeSpan.FromHours(24));
        return result;
    }
}
