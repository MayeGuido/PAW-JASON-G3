using System.Net;
using System.Text;
using Jason.API.Services;
using Jason.Models.Constants;
using Jason.Models.Entities;
using Jason.Tests.Fakes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jason.Tests;

// El servicio de ubicación real es de internet: aquí se reemplaza por respuestas fijas
public class MapServiceTests
{
    private class FakeGeo : HttpMessageHandler, IHttpClientFactory
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        public List<string> Requested { get; } = new();

        public FakeGeo(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        public HttpClient CreateClient(string name) =>
            new(this, disposeHandler: false) { BaseAddress = new Uri("http://geo.test/") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requested)
                Requested.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(_respond(request));
        }
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private const string Boardman =
        "{\"status\":\"success\",\"country\":\"United States\",\"countryCode\":\"US\",\"city\":\"Boardman\",\"lat\":45.84,\"lon\":-119.7}";

    private static (MapService Service, FakeSourceRepository Sources) Create(FakeGeo geo)
    {
        var sources = new FakeSourceRepository();
        var service = new MapService(sources, geo, new MemoryCache(new MemoryCacheOptions()), NullLogger<MapService>.Instance);
        return (service, sources);
    }

    [Fact]
    public async Task GetSourceLocations_UbicaLaFuentePorSuDominio()
    {
        var geo = new FakeGeo(_ => Json(Boardman));
        var (service, sources) = Create(geo);
        await sources.CreateAsync(new Source { Name = "NASA", Url = "https://api.nasa.gov/planetary/apod?api_key=x" });

        var result = await service.GetSourceLocationsAsync();

        var nasa = Assert.Single(result);
        Assert.True(nasa.Found);
        Assert.Equal("api.nasa.gov", nasa.Host);
        Assert.Equal("Boardman", nasa.City);
        Assert.Equal("US", nasa.CountryCode);
        Assert.Equal(45.84, nasa.Latitude);
        Assert.Equal(-119.7, nasa.Longitude);
        // Al servicio solo se le manda el dominio, nunca la URL con la clave
        Assert.Equal("/json/api.nasa.gov", Assert.Single(geo.Requested));
    }

    [Fact]
    public async Task GetSourceLocations_NoRepiteLaBusquedaDelMismoDominio()
    {
        var geo = new FakeGeo(_ => Json(Boardman));
        var (service, sources) = Create(geo);
        await sources.CreateAsync(new Source { Name = "APOD", Url = "https://api.nasa.gov/planetary/apod" });
        await sources.CreateAsync(new Source { Name = "Marte", Url = "https://api.nasa.gov/mars-photos/api/v1" });

        await service.GetSourceLocationsAsync();
        var second = await service.GetSourceLocationsAsync();

        Assert.All(second, location => Assert.True(location.Found));
        Assert.Single(geo.Requested);
    }

    [Fact]
    public async Task GetSourceLocations_DominioQueNoSeEncuentra_QuedaSinUbicar()
    {
        var (service, sources) = Create(new FakeGeo(_ => Json("{\"status\":\"fail\",\"message\":\"invalid query\"}")));
        await sources.CreateAsync(new Source { Name = "Interna", Url = "https://servidor-que-no-existe.test/api" });

        var location = Assert.Single(await service.GetSourceLocationsAsync());

        Assert.False(location.Found);
        Assert.Null(location.Latitude);
    }

    [Fact]
    public async Task GetSourceLocations_SiElServicioFalla_LasDemasFuentesSiguen()
    {
        var geo = new FakeGeo(request => request.RequestUri!.AbsolutePath.Contains("caida")
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : Json(Boardman));
        var (service, sources) = Create(geo);
        await sources.CreateAsync(new Source { Name = "Caída", Url = "https://caida.test/" });
        await sources.CreateAsync(new Source { Name = "NASA", Url = "https://api.nasa.gov/" });

        var result = await service.GetSourceLocationsAsync();

        Assert.False(result.Single(l => l.Name == "Caída").Found);
        Assert.True(result.Single(l => l.Name == "NASA").Found);
    }

    [Fact]
    public async Task GetSourceLocations_MismoPaisConNombresDistintos_QuedaConUnSoloNombre()
    {
        var geo = new FakeGeo(request => Json(request.RequestUri!.AbsolutePath.Contains("uno")
            ? "{\"status\":\"success\",\"country\":\"Estados Unidos de América (los)\",\"countryCode\":\"US\",\"city\":\"Ashburn\",\"lat\":39.0,\"lon\":-77.5}"
            : "{\"status\":\"success\",\"country\":\"Estados Unidos\",\"countryCode\":\"US\",\"city\":\"Boardman\",\"lat\":45.8,\"lon\":-119.7}"));
        var (service, sources) = Create(geo);
        await sources.CreateAsync(new Source { Name = "Uno", Url = "https://uno.test/" });
        await sources.CreateAsync(new Source { Name = "Dos", Url = "https://dos.test/" });

        var result = await service.GetSourceLocationsAsync();

        Assert.All(result, location => Assert.Equal("Estados Unidos", location.Country));
    }

    [Fact]
    public async Task GetSourceLocations_FuenteImportada_DiceDeQueGrupoVino()
    {
        var (service, sources) = Create(new FakeGeo(_ => Json(Boardman)));
        await sources.CreateAsync(new Source { Name = "Nuestra", Url = "https://nuestra.test/" });
        await sources.CreateAsync(new Source { Name = "Ajena", Url = "https://ajena.test/", Description = SourceOrigin.Describe("Grupo 7", "Memes") });

        var result = await service.GetSourceLocationsAsync();

        Assert.Null(result.Single(l => l.Name == "Nuestra").ImportedFrom);
        Assert.Equal("Grupo 7", result.Single(l => l.Name == "Ajena").ImportedFrom);
    }

    [Fact]
    public async Task GetSourceLocations_UrlInvalida_NoLlamaAlServicio()
    {
        var geo = new FakeGeo(_ => Json(Boardman));
        var (service, sources) = Create(geo);
        await sources.CreateAsync(new Source { Name = "Mala", Url = "esto no es una url" });

        var location = Assert.Single(await service.GetSourceLocationsAsync());

        Assert.False(location.Found);
        Assert.Empty(geo.Requested);
    }
}
