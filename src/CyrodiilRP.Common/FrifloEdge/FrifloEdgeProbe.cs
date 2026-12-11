using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Common.FrifloEdge;

// Throwaway: one more mod component, which pushes the engine's CellScope past bit 31. See REPRO-FRIFLO.md.
[ArchetypeMixin(Replication.ServerAuthoritative)]
[Extends(typeof(Player))]
public readonly partial struct FrifloEdgeProbe
{
    public partial int Mark { get; set; }
}
