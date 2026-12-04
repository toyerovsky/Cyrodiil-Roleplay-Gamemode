using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.SDK.Attributes;

namespace Roleplay.HungerAndThirst.Server;

// The game has no water and no drink without an effect: every potion and drink of Oblivion.esm has at least one, and the
// drinks drain attributes. Weak Potion of Respite's only effect restores 20 fatigue at once, with nothing lingering, so
// the water is a copy of it. The SDK copies an item's effects with it and cannot take them off.
[Service]
internal sealed partial class BottledWater(ICustomItems customItems, CustomFoodRegistry customFoods, SustenanceConfig config)
{
    public const string Key = "hunger.water";
    private const string Name = "Water";
    private const int Value = 1;
    private const float Weight = 0.5f;
    private static readonly FormId WeakPotionOfRespite = new(0x0000930E);

    private void Start()
    {
        customItems.Define(Key, CustomItem.CopyOf(WeakPotionOfRespite).WithName(Name).WithValue(Value).WithWeight(Weight));
        customFoods.Register(new CustomFood(Key, Name, 0, config.BottledWaterHydration));
    }
}
