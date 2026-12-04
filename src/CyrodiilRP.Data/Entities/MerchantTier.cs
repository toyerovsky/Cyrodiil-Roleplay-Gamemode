using System.Text.Json.Serialization;

namespace CyrodiilRP.Data;

// How a seller trades at the auction house, by the permit they carry: none, the Imperial office's freelance permit, or a
// chartered merchant guild's. Stored by name, and a page reads it by name.
[JsonConverter(typeof(JsonStringEnumConverter<MerchantTier>))]
public enum MerchantTier
{
    Free,
    Freelance,
    Guild,
}
