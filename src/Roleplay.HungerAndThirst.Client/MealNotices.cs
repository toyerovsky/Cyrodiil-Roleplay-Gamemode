using OblivionMP.SDK;
using OblivionMpCSharpMod;
using ReadyM.SDK.Attributes;
using Roleplay.HungerAndThirst.Common;

namespace Roleplay.HungerAndThirst.Client;

// Tells the player in the game's own HUD about the meals they had, gave or got, and why one was refused. Other people's
// meals are left to whoever wants to show them.
[Service]
public sealed partial class MealNotices(SustenanceState state, IUserInterface ui)
{
    private const float SecondsOnScreen = 3f;

    private void Start()
    {
        state.Meal += OnMeal;
        state.MealRefused += OnRefused;
    }

    private void Stop()
    {
        state.Meal -= OnMeal;
        state.MealRefused -= OnRefused;
    }

    private void OnMeal(MealNews meal)
    {
        string what = meal.Food?.Name ?? "water";
        if (meal is { ByMe: true, ToMe: true })
            Show($"You have some {what}.");
        else if (meal.ByMe)
            Show($"You give them some {what}.");
        else if (meal.ToMe)
            Show($"You are given some {what}.");
    }

    private void OnRefused(MealRefusal reason) => Show(MealRefusals.Describe(reason));

    private void Show(string text) => ui.ShowMessage(text, MessagePosition.TopLeft, SecondsOnScreen);
}
