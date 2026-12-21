using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrippledToe.Core.Storage;

/// <summary>How stored values are written as JSON, in files and in Postgres alike.</summary>
public static class StoredJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}
