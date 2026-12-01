using CyrodiilRP.Server.Players;
using CyrodiilRP.Server.Staff;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;
using Roleplay.HungerAndThirst.Server;

namespace CyrodiilRP.Server.Sustenance;

// Staff on duty are spared hunger and thirst, and get their own meters back when it ends. Leaving the game ends both.
[Service]
internal sealed partial class DutyExemption(StaffDuty duty, ISustenance sustenance, ILogger logger)
{
    private const string Holder = "CyrodiilRP.Duty";

    private void Start() => duty.Changed += OnDutyChanged;

    private void OnDutyChanged(OnlinePlayer player)
    {
        if (player.DutySince is not null)
            sustenance.Exempt(player.Id, Holder);
        else if (!sustenance.Unexempt(player.Id, Holder))
            logger.LogError("[CyrodiilRP] {Player} ended duty without the hunger exemption duty gave them.", player.Id);
    }
}
