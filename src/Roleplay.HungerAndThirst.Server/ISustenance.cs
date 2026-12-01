using ReadyM.Api.Idents;
using Roleplay.HungerAndThirst.Common;

namespace Roleplay.HungerAndThirst.Server;

/// <summary>
/// Hunger and thirst for other server mods: every player's meters, the food table, what a player carries, and feeding
/// one player from another's pack (a roleplay wheel, a healer's job, an NPC innkeeper). Inject it; it is registered by
/// this mod's entry point, so a mod using it lists <c>Roleplay.HungerAndThirst</c> in its manifest's dependencies.
/// </summary>
/// <remarks>
/// <para>Meals go through <see cref="MealEvent"/> either way, so a mod that wants to refuse or react to them, from any
/// source, handles that event rather than wrapping this.</para>
/// <para>Server thread only, like the rest of the server SDK.</para>
/// </remarks>
public interface ISustenance
{
    /// <summary>Everything that can be eaten or drunk, and what it gives.</summary>
    IReadOnlyCollection<FoodItem> Foods { get; }

    /// <summary>A player's meters, rates and tiers. False while the server isn't keeping them (not connected yet).</summary>
    bool TryGetMeters(PlayerId player, out SustenanceMeters meters);

    /// <summary>The foods and drinks of the table a player carries, with how many of each.</summary>
    IReadOnlyList<CarriedFood> CarriedBy(PlayerId player);

    /// <summary>Why <paramref name="feeder"/> can't give <paramref name="eater"/> one <paramref name="formId"/> now,
    /// or null when they can. The same player twice is a meal of one's own; 0 is a sip of water.</summary>
    MealRefusal? Check(PlayerId feeder, PlayerId eater, uint formId);

    /// <summary>
    /// Has <paramref name="feeder"/> give <paramref name="eater"/> one <paramref name="formId"/> from their pack: raises
    /// <see cref="MealEvent"/> as the feeder, so every mod sees it as theirs. Returns this mod's refusal at once, or
    /// null when the event went out; another mod may still refuse it in <c>Stage.Validate</c>.
    /// </summary>
    MealRefusal? Feed(PlayerId feeder, PlayerId eater, uint formId);

    /// <summary>
    /// Makes a custom item (<c>ICustomItems</c>, by its key) food or drink: eaten from the game's inventory, it fills the
    /// meters by these values, as a food of the table does. Call it from your mod's <c>Start</c>. The item is found by
    /// its key at each meal, so it may be defined before or after. A key registered already, or values outside the
    /// scale, throw.
    /// </summary>
    /// <remarks>
    /// <para>A custom item nobody registered still counts from the inventory as the game item it is a copy of
    /// (<c>CustomItem.CopyOf</c>): a custom water made from a drink of the table quenches like that drink. Register one
    /// to give it values of its own.</para>
    /// <para><see cref="Feed"/> does not offer custom foods: a <see cref="MealEvent"/> names its item by a form id,
    /// which a custom item lacks.</para>
    /// </remarks>
    void RegisterCustomFood(CustomFood food);

    /// <summary>Fills a player's meters to the server's start values, for a mod that gives the player a new
    /// character. The meters are kept per ReadyM account, so without this a new character inherits the last one's.</summary>
    void Refill(PlayerId player);

    /// <summary>Sets a player's meters, from 0 to <see cref="SustenanceScale.Max"/> (full), for a staff tool or a
    /// story event. A value outside the scale is held to it. The tier effects follow on the next tick.</summary>
    void SetMeters(PlayerId player, int satiety, int hydration);

    /// <summary>
    /// Spares a player hunger and thirst, such as staff on duty: the meters stop falling and read full, and the tier
    /// effects come off. <paramref name="by"/> names who holds the exemption (your mod or feature), so two mods sparing
    /// one player don't end each other's. When the last holder calls <see cref="Unexempt"/>, the player's own meters come
    /// back as they were. Meals still count towards them meanwhile.
    /// </summary>
    /// <remarks>An exemption lasts until it is lifted or the player disconnects: one who reconnects is not exempt.</remarks>
    void Exempt(PlayerId player, string by);

    /// <summary>Lifts the exemption <paramref name="by"/> held. False when that holder didn't hold the player, or another
    /// still does.</summary>
    bool Unexempt(PlayerId player, string by);

    /// <summary>Whether anyone holds the player exempt.</summary>
    bool IsExempt(PlayerId player);

    /// <summary>Every player exempt right now.</summary>
    IReadOnlyCollection<PlayerId> Exempted { get; }
}
