using System.Numerics;

namespace CyrodiilRP.Client.Building;

// The gizmo as the screen shows it, in shares of the view from its top left: its middle and the tip of each arrow, null
// for a tip behind the view or none drawn. Turning, a ring round each axis instead, its points in order, empty for one
// not shown.
internal readonly record struct GizmoOnScreen(Vector2 Origin, Vector2? X, Vector2? Y, Vector2? Z, Vector2[][] Rings);
