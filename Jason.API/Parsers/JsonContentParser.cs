using System.Text.Json;
using Jason.API.Exceptions;
using Jason.Models.Exchange;

namespace Jason.API.Parsers;

// Convierte la respuesta JSON de una fuente en fichas del formato común (ExportItem).
public class JsonContentParser : IContentParser
{
    public string Format => "json";

    public IReadOnlyList<ExportItem> Parse(string content, ExportSource source)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(content);

            List<JsonElement> jsonItems = FindItems(document.RootElement);
            List<ExportItem> result = new();
            HashSet<string> usedIds = new(StringComparer.OrdinalIgnoreCase);
            DateTime capturedAt = DateTime.UtcNow;
            int position = 1;

            foreach (JsonElement jsonItem in jsonItems)
            {
                // Contenido marcado para adultos: la app es para todo público, así que no se muestra
                if (ContentParserUtilities.ReadString(jsonItem, "nsfw", "over_18", "adult") == "true")
                    continue;

                string? title = ContentParserUtilities.ReadString(jsonItem,
                    "title", "name", "headline", "question", "text", "trackName", "collectionName");
                string? url = ContentParserUtilities.ReadString(jsonItem,
                    "url", "link", "html_url", "web_url", "uri",
                    "trackViewUrl", "collectionViewUrl", "pageURL", "postLink", "permalink");

                // La imagen puede venir como texto o dentro de un objeto (image: { medium, original })
                string? thumbnail = ContentParserUtilities.ReadMediaUrl(jsonItem,
                    "thumbnail", "thumbnail_url", "image", "image_url", "urlToImage", "banner_image",
                    "cover_image", "social_image", "artworkUrl100", "artworkUrl60", "images");

                // Archivo de audio o video (por ejemplo la vista previa de una canción de iTunes)
                string? mediaFile = ContentParserUtilities.ReadMediaUrl(jsonItem,
                    "previewUrl", "audio_url", "video_url");
                string? originalId = ContentParserUtilities.ReadString(jsonItem,
                    "id", "uuid", "guid", "slug", "key", "objectID", "trackId");

                if (string.IsNullOrWhiteSpace(originalId))
                    originalId = ContentParserUtilities.StableId(jsonItem.GetRawText());
                if (string.IsNullOrWhiteSpace(title))
                    title = source.Name + " " + position;

                // Si la dirección de la ficha es directamente una imagen (memes, fotos), también sirve de miniatura
                if (thumbnail == null && url != null
                    && ContentParserUtilities.NormalizeMediaType(null, url) is MediaTypes.Image or MediaTypes.Gif)
                {
                    thumbnail = url;
                }

                ExportItem item = new()
                {
                    Id = ContentParserUtilities.UniqueId(originalId, usedIds),
                    Title = title.Trim(),
                    MediaType = ContentParserUtilities.NormalizeMediaType(
                        ContentParserUtilities.ReadString(jsonItem, "mediaType", "media_type", "type", "kind"),
                        mediaFile ?? thumbnail ?? url),
                    CreatedAt = ContentParserUtilities.ReadDate(jsonItem, capturedAt,
                        "createdAt", "created_at", "publishedAt", "published_at", "published",
                        "date", "time", "datetime", "publication_date", "first_publish_year",
                        "releaseDate", "release_date", "premiered", "date_created", "created_utc"),
                    Category = ContentParserUtilities.NormalizeCategory(
                        ContentParserUtilities.ReadString(jsonItem, "category", "section", "topic"), source),
                    // Con un archivo de audio o video la ficha apunta a él, así la tarjeta lo puede reproducir
                    Url = mediaFile ?? url,
                    Thumbnail = thumbnail,
                    Description = ContentParserUtilities.ReadString(jsonItem,
                        "description", "summary", "abstract", "explanation", "content", "artistName"),
                    Data = ContentParserUtilities.AsObject(jsonItem)
                };

                result.Add(item);
                position++;
            }

            return result;
        }
        catch (JsonException exception)
        {
            throw ApiException.BadRequest(
                "La fuente " + source.Name + " devolvió JSON inválido: " + exception.Message);
        }
    }

    private static List<JsonElement> FindItems(JsonElement root)
    {
        List<JsonElement> result = new();

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in root.EnumerateArray())
                result.Add(item.Clone());
            return result;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            string[] possibleLists = { "results", "items", "articles", "entries", "features", "docs", "posts", "data" };

            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (possibleLists.Contains(property.Name, StringComparer.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in property.Value.EnumerateArray())
                        result.Add(item.Clone());
                    return result;
                }
            }

            // Otras APIs usan otros nombres ("memes", "collection.items"...): se toma la lista de objetos más grande
            List<JsonElement>? biggestList = FindBiggestList(root, 0);
            if (biggestList != null)
                return biggestList;
        }

        // Si no existe una lista, la respuesta completa se toma como una sola ficha.
        result.Add(root.Clone());
        return result;
    }

    // Busca, en el objeto y hasta dos niveles más abajo, la lista de objetos con más elementos.
    private static List<JsonElement>? FindBiggestList(JsonElement element, int depth)
    {
        List<JsonElement>? best = null;

        foreach (JsonProperty property in element.EnumerateObject())
        {
            List<JsonElement>? candidate = null;

            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                List<JsonElement> objects = property.Value.EnumerateArray()
                    .Where(entry => entry.ValueKind == JsonValueKind.Object)
                    .Select(entry => entry.Clone())
                    .ToList();

                if (objects.Count > 0)
                    candidate = objects;
            }
            else if (property.Value.ValueKind == JsonValueKind.Object && depth < 2)
            {
                candidate = FindBiggestList(property.Value, depth + 1);
            }

            if (candidate != null && (best == null || candidate.Count > best.Count))
                best = candidate;
        }

        return best;
    }
}