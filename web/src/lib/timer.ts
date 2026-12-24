export interface Timer {
  kind: 'focus' | 'break';
  /** Seconds left while paused. */
  left: number;
  /** Wall-clock end while running, so the count stays right after the tablet sleeps. */
  endsAt: number | null;
}

export const newTimer = (kind: Timer['kind'], minutes: number): Timer => ({ kind, left: minutes * 60, endsAt: null });

export const secondsLeft = (t: Timer, now: number) => (t.endsAt === null ? t.left : Math.max(0, Math.ceil((t.endsAt - now) / 1000)));

export const start = (t: Timer, now: number): Timer => ({ ...t, endsAt: now + t.left * 1000 });

export const pause = (t: Timer, now: number): Timer => ({ ...t, left: secondsLeft(t, now), endsAt: null });
