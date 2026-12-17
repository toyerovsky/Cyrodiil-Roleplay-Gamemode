using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.SDK.Attributes;

namespace Roleplay.Emotes.Server;

// The server half's entry point: offers IEmotes to the mods that depend on this one, before any of their services start.
[ModEntry]
public sealed partial class Mod
{
    private void Register(IDependencyRegistrar services) => services.RegisterMapping<IEmotes, Emotes>();

    private void Init(IDependencyResolver services) =>
        services.Resolve<ILogger>().LogInformation("Emotes: server half loaded with {Count} emotes.", services.Resolve<Emotes>().All.Count);
}
