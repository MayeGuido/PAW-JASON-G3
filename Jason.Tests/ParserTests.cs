using System.Text.Json;
using Jason.API.Parsers;
using Jason.Models.Exchange;

namespace Jason.Tests;

// Pruebas de los lectores de fuentes: una respuesta de API entra y salen fichas del formato común.
public class ParserTests
{
    private static readonly ExportSource Source = new() { Id = "prueba-1", Name = "Prueba", Url = "https://example.com/api" };

    private static IReadOnlyList<ExportItem> Json(string content) => new JsonContentParser().Parse(content, Source);

    [Fact]
    public void Json_CancionDeITunes_EsAudioYApuntaALaVistaPrevia()
    {
        var items = Json("""
            {"resultCount":1,"results":[{"wrapperType":"track","kind":"song","trackId":1683371581,"trackName":"Dbz",
             "artistName":"bry","collectionName":"Dbz - Single","trackViewUrl":"https://music.apple.com/us/album/dbz",
             "previewUrl":"https://audio.example/preview.m4a","artworkUrl100":"https://img.example/art.jpg",
             "releaseDate":"2023-05-19T12:00:00Z"}]}
            """);

        var item = Assert.Single(items);
        Assert.Equal("1683371581", item.Id);
        Assert.Equal("Dbz", item.Title);
        Assert.Equal(MediaTypes.Audio, item.MediaType);
        Assert.Equal("https://audio.example/preview.m4a", item.Url);
        Assert.Equal("https://img.example/art.jpg", item.Thumbnail);
        Assert.Equal("bry", item.Description);
        Assert.Equal(new DateTime(2023, 5, 19, 12, 0, 0, DateTimeKind.Utc), item.CreatedAt);
    }

    [Fact]
    public void Json_ListaDentroDeOtroObjeto_SeEncuentraSola()
    {
        var items = Json("""{"success":true,"data":{"memes":[{"id":"1","name":"Drake","url":"https://i.example/drake.jpg"},{"id":"2","name":"Gato","url":"https://i.example/gato.png"}]}}""");

        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.Equal(MediaTypes.Image, item.MediaType));
        Assert.Equal("https://i.example/drake.jpg", items[0].Thumbnail);
    }

    [Fact]
    public void Json_ImagenDentroDeUnObjeto_TomaLaMediana()
    {
        var items = Json("""[{"id":1,"name":"Serie","url":"https://tv.example/1","premiered":"2014-10-20","image":{"medium":"https://m.example/1.jpg","original":"https://o.example/1.jpg"}}]""");

        var item = Assert.Single(items);
        Assert.Equal("https://m.example/1.jpg", item.Thumbnail);
        Assert.Equal(new DateTime(2014, 10, 20, 0, 0, 0, DateTimeKind.Utc), item.CreatedAt);
    }

    [Fact]
    public void Json_ContenidoParaAdultos_SeOmite()
    {
        var items = Json("""{"count":2,"memes":[{"title":"a","url":"https://x.example/a.jpg","nsfw":true},{"title":"b","url":"https://x.example/b.png","nsfw":false}]}""");

        var item = Assert.Single(items);
        Assert.Equal("b", item.Title);
    }

    [Fact]
    public void Json_ListaConNombreConocido_TienePrioridad()
    {
        var items = Json("""{"features":[{"properties":{"title":"M 5.2 - Costa Rica"}}],"metadata":{"otra":[{"a":1},{"a":2},{"a":3}]}}""");

        var item = Assert.Single(items);
        Assert.Equal("M 5.2 - Costa Rica", item.Title);
    }

    [Fact]
    public void Json_UrlDeVideoConParametros_EsVideo()
    {
        var items = Json("""{"items":[{"id":"1","title":"Clip","url":"https://cdn.example/clip.mp4?v=3"}]}""");

        Assert.Equal(MediaTypes.Video, Assert.Single(items).MediaType);
    }

    [Fact]
    public void Json_RespuestaSinLista_EsUnaSolaFicha()
    {
        var items = Json("""{"title":"Foto del día","url":"https://apod.example/a.jpg","explanation":"Una nebulosa"}""");

        var item = Assert.Single(items);
        Assert.Equal("Foto del día", item.Title);
        Assert.Equal(MediaTypes.Image, item.MediaType);
    }

    [Fact]
    public void Xml_ImagenEnMediaThumbnail_QuedaComoMiniatura()
    {
        const string rss = """
            <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/"><channel>
              <item><title>Noticia</title><link>https://news.example/1</link><guid>n1</guid>
                <media:thumbnail width="240" height="135" url="https://img.example/n1.jpg"/></item>
            </channel></rss>
            """;

        var item = Assert.Single(new XmlContentParser().Parse(rss, Source));
        Assert.Equal("https://img.example/n1.jpg", item.Thumbnail);
        Assert.Equal("https://news.example/1", item.Url);
    }

    [Fact]
    public void Xml_PodcastConAudio_ApuntaAlArchivo()
    {
        const string rss = """
            <rss version="2.0"><channel>
              <item><title>Episodio 1</title><link>https://pod.example/1</link><guid>e1</guid>
                <enclosure url="https://pod.example/e1.mp3" type="audio/mpeg"/></item>
            </channel></rss>
            """;

        var item = Assert.Single(new XmlContentParser().Parse(rss, Source));
        Assert.Equal(MediaTypes.Audio, item.MediaType);
        Assert.Equal("https://pod.example/e1.mp3", item.Url);
        Assert.Null(item.Thumbnail);
    }
}
