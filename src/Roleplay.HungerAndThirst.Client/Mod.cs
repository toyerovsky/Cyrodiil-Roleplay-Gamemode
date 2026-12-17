using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace Roleplay.HungerAndThirst.Client;

// The mod's entry point. Services and RPC handlers are found and created on their own; this tells the page where
// its files are, hands it to the CEF bridge, and offers ILocalSustenance to the mods that depend on this one.
[ModEntry]
public sealed partial class Mod
{
    private void Register(IDependencyRegistrar services)
    {
        // Required for [SendToCef]/[ReceiveFromCef]: without it the page and the game never hear each other, and nothing
        // fails at build time.
        services.RegisterMapping<ICefRpcHandler, SustenancePage>();
        services.RegisterMapping<ILocalSustenance, LocalSustenance>();
    }

    private void Init(IDependencyResolver services)
    {
        services.Resolve<SustenancePage>().UseFolder(Path.Combine(ModDirectory, "web"));
        services.Resolve<ILogger>().LogInformation("[HungerAndThirst] Loaded.");
    }
}
