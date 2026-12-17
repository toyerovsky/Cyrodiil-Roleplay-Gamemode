using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.SDK.Attributes;

namespace Roleplay.HungerAndThirst.Server;

// The server half's entry point. Services and RPC handlers are found on their own; this tells the store where the
// server mod folder is, before any service starts, and offers ISustenance to the mods that depend on this one.
[ModEntry]
public sealed partial class Mod
{
    private void Register(IDependencyRegistrar services) => services.RegisterMapping<ISustenance, SustenanceApi>();

    private void Init(IDependencyResolver services)
    {
        services.Resolve<SustenanceStore>().UseFolder(ModDirectory);
        services.Resolve<ILogger>().LogInformation("HungerAndThirst: server half loaded from {Folder}.", ModDirectory);
    }
}
