import { ENGINE_RUN_RING_CIRCUMFERENCE, engineRunRingDashOffset } from './engine-run-ring';

describe('Engine run ring', () => {
    describe('engineRunRingDashOffset', () => {
        it('should leave the whole ring undrawn at 0 percent', () => {
            expect(engineRunRingDashOffset(0)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE, 5);
        });

        it('should draw the whole ring at 100 percent', () => {
            expect(engineRunRingDashOffset(100)).toBe(0);
        });

        it('should draw half the ring at 50 percent', () => {
            expect(engineRunRingDashOffset(50)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE / 2, 5);
        });

        it('should clamp a percentage above 100', () => {
            expect(engineRunRingDashOffset(140)).toBe(0);
        });

        it('should clamp a negative percentage', () => {
            expect(engineRunRingDashOffset(-5)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE, 5);
        });

        it('should treat a missing percentage as 0', () => {
            expect(engineRunRingDashOffset(undefined)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE, 5);
            expect(engineRunRingDashOffset(null)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE, 5);
            expect(engineRunRingDashOffset(NaN)).toBeCloseTo(ENGINE_RUN_RING_CIRCUMFERENCE, 5);
        });
    });
});
