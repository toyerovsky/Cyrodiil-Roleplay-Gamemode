namespace CyrodiilRP.Server.Ground;

// One step of a round, timed from the round's start. SecondsLeft is the warning's lead, 0 for the clearing.
internal readonly record struct GroundClearingStep(TimeSpan At, GroundClearingStepKind Kind, int SecondsLeft);
