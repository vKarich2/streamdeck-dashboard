/** Level under a finger. The ends are easy to reach: the last 7px on each side already count as 0 and 100. */
export function levelAt(x: number, left: number, width: number): number {
  const edge = 7;
  const share = (x - left - edge) / (width - 2 * edge);
  return Math.round(Math.max(0, Math.min(1, share)) * 100);
}

/**
 * A finger moves faster than the PC answers. Sends one level at a time,
 * and after each answer only the newest of those that came meanwhile.
 */
export function latestOnly<T>(send: (value: T) => Promise<unknown>): (value: T) => void {
  let busy = false;
  let next: { value: T } | null = null;
  return async function push(value: T) {
    next = { value };
    if (busy) return;
    busy = true;
    while (next) {
      const current: { value: T } = next;
      next = null;
      await send(current.value);
    }
    busy = false;
  };
}
