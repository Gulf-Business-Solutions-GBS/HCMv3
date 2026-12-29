/** Radius of the Run Progress ring, in the units of its 120 x 120 viewBox. */
export const ENGINE_RUN_RING_RADIUS = 50;

/** The ring's full circumference: the dash length that draws a complete circle. */
export const ENGINE_RUN_RING_CIRCUMFERENCE = 2 * Math.PI * ENGINE_RUN_RING_RADIUS;

/**
 * How much of the ring to leave undrawn for a run at `percent`: the whole circumference at 0, nothing at 100.
 * A missing or out-of-range percentage is clamped, so the ring can never overdraw or draw backwards.
 */
export function engineRunRingDashOffset(percent: number | undefined | null): number {
    const value = Number.isFinite(percent) ? (percent as number) : 0;
    const clamped = Math.min(100, Math.max(0, value));
    return ENGINE_RUN_RING_CIRCUMFERENCE * (1 - clamped / 100);
}
