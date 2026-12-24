export const plot = { left: 38, right: 348, top: 22, bottom: 180 };

export interface ChartPath {
  line: string;
  area: string;
  peak: { x: number; y: number; value: number };
}

/** Smooth line through the values, the area under it and the highest point. Null when there is nothing to draw. */
export function chartPath(values: number[], max: number): ChartPath | null {
  if (values.length < 2) return null;
  const { left, right, top, bottom } = plot;
  const points = values.map((value, i) => ({
    x: left + ((right - left) * i) / (values.length - 1),
    y: bottom - ((bottom - top) * Math.min(Math.max(value, 0), max)) / max,
    value
  }));
  let line = `M${points[0].x} ${points[0].y}`;
  for (let i = 1; i < points.length; i++) {
    const a = points[i - 1];
    const b = points[i];
    const mid = (a.x + b.x) / 2;
    line += ` C${mid} ${a.y} ${mid} ${b.y} ${b.x} ${b.y}`;
  }
  const peak = points.reduce((best, p) => (p.value > best.value ? p : best));
  return { line, area: `${line} L${right} ${bottom} L${left} ${bottom} Z`, peak };
}
