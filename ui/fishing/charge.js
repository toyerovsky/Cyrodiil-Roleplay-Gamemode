// FishingReach.Nearest: a cast at no power lands this far, in centimetres.
export const NEAREST_CAST_CM = 150;

// The cast's power while Space is held, as FishingCharge.PowerAt: up from nothing to full in upMs, back down, up again.
export function findPower(heldMs, upMs) {
  const phase = (Math.max(0, heldMs) / upMs) % 2;
  return phase <= 1 ? phase : 2 - phase;
}

// How far a cast of this power goes with a rod of this reach, as CastFlight.Distance.
export function findCastCm(power, reachCm) {
  const farthest = Math.max(reachCm, NEAREST_CAST_CM);
  return NEAREST_CAST_CM + Math.min(1, Math.max(0, power)) * (farthest - NEAREST_CAST_CM);
}
