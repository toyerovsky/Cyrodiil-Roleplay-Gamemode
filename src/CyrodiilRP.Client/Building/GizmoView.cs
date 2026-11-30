namespace CyrodiilRP.Client.Building;

// The gizmo as the architect page reads it: each point two numbers, x and y, a tip behind the view null. Rings: one an
// axis while turning, its points' numbers one after another, empty for one not shown.
internal sealed record GizmoView(float[] Origin, float[]? X, float[]? Y, float[]? Z, float[][] Rings);
