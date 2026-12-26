export const plot = { left: 38, right: 348, top: 22, bottom: 180 };

export interface ChartPath {
  line: string;
  area: string;
  peak: { x: number; y: number; value: number };
}

/**
 * Smooth line through the values, the area under it and the highest point. Null when there is nothing to draw.
 * `slots` is how many points fill the whole width: a shorter list sits at the right end. A null value breaks the line.
 */
export function chartPath(values: (number | null)[], max: number, slots = values.length): ChartPath | null {
  const { left, right, top, bottom } = plot;
  const parts: { x: number; y: number; value: number }[][] = [[]];
  values.forEach((value, i) => {
    if (value === null) parts.push([]);
    else
      parts[parts.length - 1].push({
        x: right - ((right - left) * (values.length - 1 - i)) / (slots - 1),
        y: bottom - ((bottom - top) * Math.min(Math.max(value, 0), max)) / max,
        value
      });
  });

  const lines: string[] = [];
  let area = '';
  let peak: ChartPath['peak'] | null = null;
  for (const points of parts) {
    if (points.length < 2) continue;
    let line = `M${points[0].x} ${points[0].y}`;
    for (let i = 1; i < points.length; i++) {
      const a = points[i - 1];
      const b = points[i];
      const mid = (a.x + b.x) / 2;
      line += ` C${mid} ${a.y} ${mid} ${b.y} ${b.x} ${b.y}`;
    }
    lines.push(line);
    area += `${line} L${points[points.length - 1].x} ${bottom} L${points[0].x} ${bottom} Z`;
    for (const point of points) if (!peak || point.value > peak.value) peak = point;
  }
  return peak && { line: lines.join(' '), area, peak };
}
