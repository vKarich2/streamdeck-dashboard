import type { PcState } from './client';
import type { IconName } from './icons';
import type { StatId } from './layout';

const dash = '–';
const days = ['воскресенье', 'понедельник', 'вторник', 'среда', 'четверг', 'пятница', 'суббота'];
const months = ['января', 'февраля', 'марта', 'апреля', 'мая', 'июня', 'июля', 'августа', 'сентября', 'октября', 'ноября', 'декабря'];

const two = (n: number) => (n < 10 ? '0' : '') + n;
const withUnit = (n: number | null | undefined, unit: string) => (n == null ? dash : Math.round(n) + unit);

export const weekday = (d: Date) => days[d.getDay()];
export const dayMonth = (d: Date) => `${d.getDate()} ${months[d.getMonth()]}`;
export const clock = (d: Date) => `${two(d.getHours())}:${two(d.getMinutes())}`;
export const minutesSeconds = (s: number) => `${Math.floor(s / 60)}:${two(Math.floor(s % 60))}`;
export const decimal = (n: number) => String(Math.round(n * 10) / 10).replace('.', ',');
export const degrees = (n: number) => `${Math.round(n)}°`.replace('-', '−');

/** Seconds into the track at `pcNow`, the current time by the PC clock. */
export function trackPosition(media: NonNullable<PcState['media']>, pcNow: number): number | null {
  if (media.positionSec == null) return null;
  const passed = media.playing && media.positionAtMs != null ? Math.max(0, pcNow - media.positionAtMs) / 1000 : 0;
  return Math.max(0, Math.min(media.positionSec + passed, media.durationSec ?? Infinity));
}

const weatherIcons: Record<string, IconName> = {
  sun: 'sun',
  moon: 'moon',
  'cloud-sun': 'cloud-sun',
  'cloud-moon': 'cloud-moon',
  cloud: 'cloud',
  fog: 'cloud-fog',
  rain: 'cloud-rain',
  snow: 'snowflake',
  storm: 'cloud-lightning'
};

export function readWeather(weather: PcState['weather']): { icon: IconName | null; temp: string; text: string; city: string } {
  return {
    icon: weather?.temp == null ? null : (weatherIcons[weather.icon ?? ''] ?? 'cloud'),
    temp: weather?.temp == null ? dash : degrees(weather.temp),
    text: !weather ? 'Нет данных' : weather.text + (weather.nightTemp == null ? '' : `, ночью ${degrees(weather.nightTemp)}`),
    city: weather?.city ? (weather.rough ? `Примерно: ${weather.city}` : weather.city) : weather?.auto === false ? '' : 'Город не определён'
  };
}

export interface StatView {
  icon: IconName;
  label: string;
  value: string;
  note: string;
}

function loadNote(percent: number | null | undefined, temp: number | null | undefined) {
  if (temp != null) return `температура ${withUnit(temp, '°')}`;
  return percent == null ? 'нет данных' : 'загрузка';
}

export function readStat(id: StatId, s: PcState): StatView {
  switch (id) {
    case 'cpuLoad':
      return { icon: 'cpu', label: 'Процессор', value: withUnit(s.system?.cpuPercent, '%'), note: loadNote(s.system?.cpuPercent, s.system?.cpuTemp) };
    case 'gpuLoad':
      return { icon: 'graphics-card', label: 'Видеокарта', value: withUnit(s.system?.gpuPercent, '%'), note: loadNote(s.system?.gpuPercent, s.system?.gpuTemp) };
    case 'cpuTemp':
      return { icon: 'cpu', label: 'Процессор', value: withUnit(s.system?.cpuTemp, '°'), note: `загрузка ${withUnit(s.system?.cpuPercent, '%')}` };
    case 'gpuTemp':
      return { icon: 'graphics-card', label: 'Видеокарта', value: withUnit(s.system?.gpuTemp, '°'), note: `загрузка ${withUnit(s.system?.gpuPercent, '%')}` };
    case 'memory':
      return {
        icon: 'memory',
        label: 'Память',
        value: s.system?.ramUsedGb == null ? dash : `${decimal(s.system.ramUsedGb)} ГБ`,
        note: s.system?.ramTotalGb == null ? 'нет данных' : `из ${Math.round(s.system.ramTotalGb)} ГБ`
      };
    case 'fps':
      return { icon: 'gauge', label: 'Кадры', value: withUnit(s.fps, ''), note: 'в секунду' };
    case 'focus':
      return {
        icon: 'timer',
        label: 'Фокус сегодня',
        value: s.focus ? `${Math.floor(s.focus.todayMinutes / 60)} ч ${two(s.focus.todayMinutes % 60)}` : dash,
        note: s.focus ? `цель ${decimal(s.focus.goalMinutes / 60)} ч` : 'нет данных'
      };
  }
}
