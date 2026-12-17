using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.SDK.Attributes;

namespace Roleplay.Emotes.Client;

// The client half's entry point: offers ILocalEmotes to the mods that depend on this one.
[ModEntry]
public sealed partial class Mod
{
    private void Register(IDependencyRegistrar services) => services.RegisterMapping<ILocalEmotes, EmotePlayback>();

    private void Init(IDependencyResolver services) => services.Resolve<ILogger>().LogInformation("Emotes: client half loaded.");
}
