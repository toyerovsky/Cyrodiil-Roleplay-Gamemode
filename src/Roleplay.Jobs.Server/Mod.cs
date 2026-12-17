using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.SDK.Attributes;

namespace Roleplay.Jobs.Server;

// The server half's entry point. Services and RPC handlers are found on their own; this tells the stores where the
// server mod folder is, before any service starts, and offers IJobForemen to the mods that depend on this one.
[ModEntry]
public sealed partial class Mod
{
    private void Register(IDependencyRegistrar services) => services.RegisterMapping<IJobForemen, JobForemen>();

    private void Init(IDependencyResolver services)
    {
        services.Resolve<HerbRegistry>().UseFolder(ModDirectory);
        services.Resolve<FelledTreeStore>().UseFolder(ModDirectory);
        services.Resolve<OreNodeStore>().UseFolder(ModDirectory);
        services.Resolve<CarryableStore>().UseFolder(ModDirectory);
        services.Resolve<DocksStore>().UseFolder(ModDirectory);
        services.Resolve<WageStore>().UseFolder(ModDirectory);
        services.Resolve<JobAreas>().UseFolder(ModDirectory);
        services.Resolve<ILogger>().LogInformation("Jobs: server half loaded from {Folder}.", ModDirectory);
    }
}
