import { expect, test } from 'vitest';
import { chartPath, plot } from './chart';
import { degrees, minutesSeconds, readStat, readWeather, trackPosition } from './format';
import { latestOnly, levelAt } from './volume';
import { newTimer, pause, secondsLeft, start } from './timer';

test('timer counts by the clock, survives sleep and stops at zero', () => {
  const running = start(newTimer('focus', 25), 0);
  expect(secondsLeft(running, 60_000)).toBe(24 * 60);
  expect(secondsLeft(running, 60 * 60_000)).toBe(0);
  const paused = pause(running, 60_000);
  expect(secondsLeft(paused, 999_999)).toBe(24 * 60);
  expect(secondsLeft(start(paused, 100_000), 110_000)).toBe(24 * 60 - 10);
});

test('chart keeps values above the scale inside the plot', () => {
  const path = chartPath([10, 500, 20], 90)!;
  expect(path.peak).toMatchObject({ y: plot.top, value: 500 });
  expect(chartPath([10], 90)).toBeNull();
});

test('short history sits at the right end of the chart, gaps stay empty', () => {
  const path = chartPath([10, 20, null, 30, 40], 100, 61)!;
  const step = (plot.right - plot.left) / 60;
  expect(path.line.match(/M/g)).toHaveLength(2);
  expect(path.line.indexOf(`M${plot.right - 4 * step} `)).toBe(0);
  expect(path.peak).toMatchObject({ x: plot.right, value: 40 });
  expect(chartPath([null, 10, null, 20], 100)).toBeNull();
});

test('a card names the load when the PC does not report the temperature', () => {
  expect(readStat('cpuLoad', { system: { cpuPercent: 48, cpuTemp: 61 } }).note).toBe('температура 61°');
  expect(readStat('cpuLoad', { system: { cpuPercent: 48, cpuTemp: null } }).note).toBe('загрузка');
  expect(readStat('gpuLoad', { system: null }).note).toBe('нет данных');
});

test('missing data is a dash, zero is a value', () => {
  expect(readStat('cpuLoad', {}).value).toBe('–');
  expect(readStat('cpuLoad', { system: { cpuPercent: 0 } }).value).toBe('0%');
  expect(readStat('memory', { system: { ramUsedGb: 11.24, ramTotalGb: 31.9 } })).toMatchObject({ value: '11,2 ГБ', note: 'из 32 ГБ' });
});

test('track position follows the PC clock and stops at the end', () => {
  const media = { playing: true, positionSec: 100, durationSec: 120, positionAtMs: 1000 };
  expect(trackPosition(media, 6000)).toBe(105);
  expect(trackPosition(media, 999_000)).toBe(120);
  expect(trackPosition({ ...media, playing: false }, 6000)).toBe(100);
  expect(trackPosition({ playing: true, positionSec: null }, 6000)).toBeNull();
});

test('formats', () => {
  expect(degrees(-3.4)).toBe('−3°');
  expect(degrees(-0.4)).toBe('0°');
  expect(minutesSeconds(134)).toBe('2:14');
});

test('volume follows the finger and stops at the ends', () => {
  expect(levelAt(50, 0, 100)).toBe(50);
  expect([levelAt(5, 0, 100), levelAt(-40, 0, 100)]).toEqual([0, 0]);
  expect([levelAt(95, 0, 100), levelAt(900, 0, 100)]).toEqual([100, 100]);
});

test('while the PC is busy only the newest volume waits', async () => {
  const sent: number[] = [];
  let answer = () => {};
  const push = latestOnly((level: number) => {
    sent.push(level);
    return new Promise<void>((resolve) => (answer = resolve));
  });
  [1, 2, 3].forEach(push);
  expect(sent).toEqual([1]);
  answer();
  await Promise.resolve();
  expect(sent).toEqual([1, 3]);
  answer();
  await Promise.resolve();
  push(4);
  expect(sent).toEqual([1, 3, 4]);
});

test('weather shows a dash and the reason when there is no temperature', () => {
  expect(readWeather(undefined)).toEqual({ icon: null, temp: '–', text: 'Нет данных', city: 'Город не определён' });
  expect(readWeather({ temp: null, text: 'Выбери город', auto: true })).toMatchObject({ icon: null, temp: '–', text: 'Выбери город' });
  expect(readWeather({ temp: -3.4, text: 'Снег', nightTemp: -7, icon: 'snow', city: 'Казань', auto: false })).toEqual({
    icon: 'snowflake', temp: '−3°', text: 'Снег, ночью −7°', city: 'Казань'
  });
  expect(readWeather({ temp: 9, text: 'Ясно', city: 'Казань', auto: true, rough: true }).city).toBe('Примерно: Казань');
});
