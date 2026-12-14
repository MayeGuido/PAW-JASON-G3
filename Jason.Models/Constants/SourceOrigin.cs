namespace Jason.Models.Constants;

// Marca de las fuentes que llegaron al importar el archivo de otro grupo.
// La tabla Sources la definió el profesor y no se le agregan columnas: la marca va al inicio de la descripción.
public static class SourceOrigin
{
    public const string ImportedPrefix = "Importada de ";

    // "Importada de Grupo 7. Noticias del espacio" -> "Grupo 7"
    public static string? ImportedFrom(string? description)
    {
        if (description is null || !description.StartsWith(ImportedPrefix, StringComparison.Ordinal))
            return null;

        string rest = description[ImportedPrefix.Length..];
        int end = rest.IndexOf('.');
        string group = (end >= 0 ? rest[..end] : rest).Trim();
        return group.Length > 0 ? group : null;
    }

    public static string Describe(string? group, string? description)
    {
        // El punto separa el grupo de la descripción, así que el nombre del grupo no puede llevar puntos
        string name = string.IsNullOrWhiteSpace(group) ? "" : group.Replace(".", "").Trim();
        string mark = ImportedPrefix + (name.Length > 0 ? name : "otro grupo");
        return string.IsNullOrWhiteSpace(description) ? mark : mark + ". " + description.Trim();
    }
}
