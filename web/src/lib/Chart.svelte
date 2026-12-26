<script lang="ts">
  import { chartPath, plot } from './chart';
  import { decimal } from './format';

  interface Props {
    title: string;
    values: (number | null)[];
    /** Points that fill the whole width. */
    slots?: number;
    max: number;
    unit: string;
    ticks: string[];
  }
  let { title, values, slots, max, unit, ticks }: Props = $props();

  const path = $derived(chartPath(values, max, slots));
  const steps = $derived(max % 3 ? 4 : 3);
  const lines = $derived(Array.from({ length: steps + 1 }, (_, i) => ({ y: plot.bottom - ((plot.bottom - plot.top) * i) / steps, value: (max * i) / steps })));
  const summary = $derived(path ? `${title}, максимум ${decimal(path.peak.value)}${unit}` : `${title}: нет данных`);
</script>

<svg class="chart" role="img" aria-label={summary} width="352" height="208" viewBox="0 0 352 208">
  <defs>
    <linearGradient id="chart-fill" x1="0" x2="0" y1="0" y2="1">
      <stop offset="0" stop-color="#7C5CFC" />
      <stop offset="1" stop-color="#7C5CFC" stop-opacity="0.18" />
    </linearGradient>
  </defs>
  {#each lines as line}
    <line class="chart-rule" x1={plot.left} x2={plot.right} y1={line.y} y2={line.y} />
    <text x="30" y={line.y + 4} text-anchor="end">{line.value}</text>
  {/each}
  {#if path}
    <path d={path.area} fill="url(#chart-fill)" />
    <path class="chart-line" d={path.line} />
    <g transform="translate({Math.min(path.peak.x, 322)} {path.peak.y})">
      <path class="chart-tip" d="M-5 -15 L5 -15 L0 -8 Z" />
      <rect class="chart-tip" x="-25" y="-39" width="50" height="25" rx="5" />
      <text class="chart-tip-text" y="-21" text-anchor="middle">{decimal(path.peak.value)}{unit}</text>
      <circle class="chart-tip" r="5" />
    </g>
  {:else}
    <text x="193" y="105" text-anchor="middle">Нет данных</text>
  {/if}
  {#each ticks as tick, i}
    <text x={54 + (276 * i) / (ticks.length - 1)} y="203" text-anchor="middle">{tick}</text>
  {/each}
</svg>
