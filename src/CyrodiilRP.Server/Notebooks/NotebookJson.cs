using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Notebooks;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(NotebookWindowView))]
internal sealed partial class NotebookJson : JsonSerializerContext
{
    // Letters as they are, not as escapes six bytes long, so a full notebook fits one message (NotebookSettings.Check).
    // The page parses the JSON and never puts it into HTML as it is.
    public static NotebookJson Letters { get; } = new(new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter<NotebookOrnaments>() },
    });
}
