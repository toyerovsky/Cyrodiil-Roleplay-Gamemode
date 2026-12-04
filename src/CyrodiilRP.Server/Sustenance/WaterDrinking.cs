using CyrodiilRP.Server.Interactions;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Players;
using ReadyM.SDK.Attributes;
using Roleplay.HungerAndThirst.Common;
using Roleplay.HungerAndThirst.Server;

namespace CyrodiilRP.Server.Sustenance;

// A sip of the lake or river the player swims in, from the G wheel, through the Hunger and Thirst mod. The wedge shows only while there is water to drink.
[Service]
internal sealed partial class WaterDrinking(SelfMenu self, WheelRules rules, ISustenance sustenance)
{
    private const string DrinkOption = "self.drink_water";
    private const int DrinkOrder = 34;

    // The Hunger and Thirst mod's item for the water the player is in.
    private const uint Water = 0;

    private void Start() => self.Add(new SelfOption
    {
        Id = DrinkOption,
        Label = FeedingText.DrinkOption,
        Icon = WheelIcons.Flask,
        Order = DrinkOrder,
        State = CheckDrink,
        Run = Drink,
    });

    private OptionState CheckDrink(OnlinePlayer player) => sustenance.Check(player.Id, player.Id, Water) switch
    {
        null => OptionState.Open,
        MealRefusal.TooSoon => OptionState.Close(FeedingText.DrinkStill),
        MealRefusal.NoWater or MealRefusal.NotInWorld or MealRefusal.FeederDead or MealRefusal.EaterDead => OptionState.Hidden,
        { } other => throw new InvalidOperationException($"Hunger and Thirst refused the player's own water with {other}."),
    };

    private void Drink(OnlinePlayer player)
    {
        if (sustenance.Feed(player.Id, player.Id, Water) is { } refusal)
            rules.Notify(player, Describe(refusal));
    }

    private static Phrase Describe(MealRefusal refusal) => refusal switch
    {
        MealRefusal.TooSoon => FeedingText.DrinkStill,
        MealRefusal.NoWater => FeedingText.DrinkNoWater,
        MealRefusal.NotInWorld or MealRefusal.FeederDead or MealRefusal.EaterDead => FeedingText.DrinkFailed,
        MealRefusal.NotFood or MealRefusal.NotCarried or MealRefusal.WaterForOthers or MealRefusal.TooFar or MealRefusal.Other
            => throw new InvalidOperationException($"Hunger and Thirst refused the player's own water with {refusal}."),
    };
}
