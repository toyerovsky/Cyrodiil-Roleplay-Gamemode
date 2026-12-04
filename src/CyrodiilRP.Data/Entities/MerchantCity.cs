using System.Text.Json.Serialization;

namespace CyrodiilRP.Data;

// The home city of a chartered merchant guild, one of Cyrodiil's cities in 3E 433, whose colour its seal takes. None: a
// faction no charter makes a merchant guild. Stored by name, and a page reads it by name.
[JsonConverter(typeof(JsonStringEnumConverter<MerchantCity>))]
public enum MerchantCity
{
    None,
    ImperialCity,
    Anvil,
    Bravil,
    Bruma,
    Cheydinhal,
    Chorrol,
    Leyawiin,
    Skingrad,
}
