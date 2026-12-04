using System.Text.Json.Serialization;

namespace CyrodiilRP.Data;

// What kind of faction it is, chosen at founding: each kind has perks of its own (FactionPerks on the server). Society:
// anything that is none of the guilds, and every faction founded before there were kinds. Stored by name, and a page
// reads it by name.
[JsonConverter(typeof(JsonStringEnumConverter<FactionCategory>))]
public enum FactionCategory
{
    Merchants,
    Adventurers,
    Craftsmen,
    Wizards,
    Society,
}
