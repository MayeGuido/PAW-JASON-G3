using System.Net;
using System.Text;
using Jason.API.Exceptions;
using Jason.API.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jason.Tests;

// El traductor real es un servicio de internet: aquí se reemplaza por respuestas fijas
public class TranslationServiceTests
{
    private class FakeTranslator : HttpMessageHandler, IHttpClientFactory
    {
        private readonly Func<HttpResponseMessage> _respond;
        public int Calls;

        public FakeTranslator(Func<HttpResponseMessage> respond) => _respond = respond;

        public HttpClient CreateClient(string name) =>
            new(this, disposeHandler: false) { BaseAddress = new Uri("https://traductor.test/") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(_respond());
        }
    }

    private static HttpResponseMessage Json(string status, string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            "{\"responseStatus\":" + status + ",\"responseData\":{\"translatedText\":\"" + text + "\"}}",
            Encoding.UTF8, "application/json")
    };

    private static TranslationService Create(FakeTranslator translator) =>
        new(translator, new MemoryCache(new MemoryCacheOptions()), NullLogger<TranslationService>.Instance);

    [Fact]
    public async Task ToSpanish_TraduceYNoRepiteLaPeticion()
    {
        var translator = new FakeTranslator(() => Json("200", "Hola mundo"));
        var service = Create(translator);

        var first = await service.ToSpanishAsync(new[] { "Hello world" });
        var second = await service.ToSpanishAsync(new[] { "Hello world" });

        Assert.Equal("Hola mundo", first[0]);
        Assert.Equal("Hola mundo", second[0]);
        Assert.Equal(1, translator.Calls);
    }

    [Fact]
    public async Task ToSpanish_TextoQueYaEstaEnEspanol_SeDejaIgual()
    {
        var service = Create(new FakeTranslator(() => Json("\"403\"", "PLEASE SELECT TWO DISTINCT LANGUAGES")));

        var result = await service.ToSpanishAsync(new[] { "Hola" });

        Assert.Equal("Hola", result[0]);
    }

    [Fact]
    public async Task ToSpanish_SinConexion_DaServicioNoDisponible()
    {
        var service = Create(new FakeTranslator(() => new HttpResponseMessage(HttpStatusCode.BadGateway)));

        var error = await Assert.ThrowsAsync<ApiException>(() => service.ToSpanishAsync(new[] { "Hello" }));

        Assert.Equal(503, error.StatusCode);
    }

    [Fact]
    public async Task ToSpanish_LimiteDiarioAgotado_LoAvisa()
    {
        var service = Create(new FakeTranslator(() => Json("429", "MYMEMORY WARNING")));

        var error = await Assert.ThrowsAsync<ApiException>(() => service.ToSpanishAsync(new[] { "Hello" }));

        Assert.Contains("límite diario", error.Message);
    }
}
