using System.Reflection;
using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Tests.Admin;

public sealed class AdminRulesTests
{
    [Theory]
    [InlineData("0", 0f)]
    [InlineData("13", 13f)]
    [InlineData("13:30", 13.5f)]
    [InlineData("23:59", 23f + 59f / 60f)]
    public void An_hour_is_taken_whole_or_with_its_minutes(string text, float hour)
    {
        Assert.True(WorldCommands.TryHour(text, out var parsed));
        Assert.Equal(hour, parsed, 0.0001f);
    }

    [Theory]
    [InlineData("24")]
    [InlineData("7:60")]
    [InlineData("-1")]
    [InlineData("noon")]
    [InlineData("1:2:3")]
    public void Anything_else_is_no_hour(string text)
    {
        Assert.False(WorldCommands.TryHour(text, out _));
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("40", 40)]
    [InlineData("500", CreatureCommands.MostMetres)]
    public void A_kill_reaches_from_1_to_500_metres(string text, int metres)
    {
        Assert.True(CreatureCommands.TryMetres(text, out var parsed));
        Assert.Equal(metres, parsed);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("501")]
    [InlineData("-5")]
    [InlineData("2.5")]
    [InlineData("far")]
    public void Any_other_reach_is_refused(string text)
    {
        Assert.False(CreatureCommands.TryMetres(text, out _));
    }

    [Theory]
    [InlineData(90f, 780f, 690f)]
    [InlineData(720f, 720f, 0f)]
    [InlineData(1428f, 720f, 732f)]
    [InlineData(1439f, 0f, 1f)]
    public void A_time_of_day_already_gone_by_is_the_next_days(float nowMinutes, float wantedMinutes, float minutesUntil)
    {
        Assert.Equal(minutesUntil, WorldCommands.MinutesUntil(nowMinutes, wantedMinutes));
    }

    [Fact]
    public void A_step_is_a_direction_ahead_without_one_and_whole_metres()
    {
        AssertStep("", StepDirection.Ahead, TeleportCommands.DefaultStepMetres);
        AssertStep("8", StepDirection.Ahead, 8);
        AssertStep("up", StepDirection.Up, TeleportCommands.DefaultStepMetres);
        AssertStep("down 50", StepDirection.Down, TeleportCommands.MostStepMetres);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("51")]
    [InlineData("-3")]
    [InlineData("2.5")]
    [InlineData("sideways")]
    [InlineData("3 up")]
    [InlineData("up 3 more")]
    public void Anything_else_is_no_step(string typed) => Assert.False(TeleportCommands.TryReadStep(Split(typed), out _, out _));

    // A button runs a command the registry knows by a permission, so its checks and the audit are the command's own.
    [Fact]
    public void Every_button_runs_a_staff_command()
    {
        var declared = typeof(StaffPermissions).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (string)field.GetRawConstantValue()!);

        Assert.Subset(declared.ToHashSet(), AdminActions.Commands.ToHashSet());
        Assert.Equal(AdminActions.Commands.Count, AdminActions.Commands.Distinct().Count());
    }

    [Fact]
    public void Players_the_audit_the_rolls_and_the_factions_show_to_every_holder_of_the_panel_and_the_rest_only_with_something_to_use()
    {
        Assert.Equal([AdminTabs.Players, AdminTabs.Audit, AdminTabs.Dice, AdminTabs.Gambling, AdminTabs.Factions], AdminActions.ListTabs(_ => false));
        Assert.Equal([AdminTabs.Players, AdminTabs.Sanctions, AdminTabs.Audit, AdminTabs.Dice, AdminTabs.Gambling, AdminTabs.Factions],
            AdminActions.ListTabs(name => name == StaffPermissions.Unmute));
        Assert.Equal([AdminTabs.Players, AdminTabs.Audit, AdminTabs.World, AdminTabs.Dice, AdminTabs.Gambling, AdminTabs.Factions],
            AdminActions.ListTabs(name => name == StaffPermissions.Teleport));
    }

    private static void AssertStep(string typed, StepDirection direction, int metres)
    {
        Assert.True(TeleportCommands.TryReadStep(Split(typed), out var read, out var far));
        Assert.Equal(direction, read);
        Assert.Equal(metres, far);
    }

    private static string[] Split(string typed) => typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
