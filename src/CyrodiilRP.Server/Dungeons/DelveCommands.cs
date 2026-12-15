using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Dungeons;

// /adelve: the tier of the reward chest of the run the staff member is in, before or after it drops, for trying each
// one. The shares taken are given back, and everyone inside is marked again with the new glow and name.
[Service]
internal sealed partial class DelveCommands(CommandRegistry commands, DungeonRunRegistry runs, DelveChestRegistry chests, Audit audit)
{
    private const string TierAction = "admin.delve_tier";

    private void Start() => commands.AddStaff(StaffPermissions.Delve, AdminText.CmdDelve, SetTier);

    private void SetTier(CommandCall call)
    {
        if (call.Words.Count != 1 || !Enum.TryParse<DelveTier>(call.Words[0], ignoreCase: true, out var tier) || !Enum.IsDefined(tier)
            || int.TryParse(call.Words[0], out _))
        {
            call.Refuse(AdminText.DelveUsage);
            return;
        }

        var run = runs.All.FirstOrDefault(run => run.Inside.Contains(call.Sender.ReadyMId));
        if (run is null || chests.Find(run.EntranceArea) is not { State: DelveChestState.Fighting or DelveChestState.Settling or DelveChestState.Placing or DelveChestState.Open } chest)
        {
            call.Refuse(AdminText.DelveNoChest);
            return;
        }

        chests.Put(chest with { Tier = tier, Claimed = [], Marked = [] });
        audit.Log(TierAction, call.Sender.Ref, details: new TierDetails(run.Entrance.ToManaged(), tier.ToString()));
        call.Reply(AdminText.DelveTierSet(tier.ToString()));
    }

    private sealed record TierDetails(string Area, string Tier);
}
