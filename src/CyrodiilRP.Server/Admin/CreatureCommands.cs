using System.Globalization;
using System.Numerics;
using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Admin;

// /akill: the creatures and bandits the spawners made around a member of the staff die. A health of 0 the server
// writes reaches the game that runs the creature, which kills it, so its body stays to be looted.
[Service]
internal sealed partial class CreatureCommands(CommandRegistry commands, IEntities entities, Audit audit)
{
    public const int MostMetres = 500;

    private const float CentimetresPerMetre = 100f;
    private const string KillAction = "admin.kill";

    private void Start() => commands.AddStaff(StaffPermissions.Kill, AdminText.CmdKill, Kill);

    public static bool TryMetres(string text, out int metres) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out metres) && metres is >= 1 and <= MostMetres;

    private void Kill(CommandCall call)
    {
        if (call.Words.Count != 1 || !TryMetres(call.Words[0], out var metres))
        {
            call.Refuse(AdminText.KillUsage(MostMetres));
            return;
        }

        if (!entities.TryLookup(call.Sender.Id, out MainCharacter main) || !entities.TryGetScope(main, out Area area))
        {
            call.Refuse(AdminText.NotInWorld(call.Sender.Name));
            return;
        }

        var reach = metres * CentimetresPerMetre;
        var killed = 0;
        foreach (var npc in entities.Query<Npc>())
        {
            if (npc.SpawnerRefId == 0 || Vector3.Distance(npc.Position, main.Position) > reach)
                continue;

            if (!entities.TryGetScope(npc, out Area at) || at.FullAreaId != area.FullAreaId)
                continue;

            if (!EntityHandle.Of(npc).TryAs<Vitals>(out var vitals) || vitals.IsDead)
                continue;

            vitals.Hp = 0f;
            killed++;
        }

        audit.Log(KillAction, call.Sender.Ref, details: new KillDetails(area.FullAreaId.Area.ToManaged(), metres, killed));
        call.Reply(AdminText.Killed(killed, metres));
    }

    private sealed record KillDetails(string Area, int Metres, int Killed);
}
