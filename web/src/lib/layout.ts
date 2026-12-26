import type { IconName } from './icons';

/**
 * What is on each screen. Buttons without an `action` are placeholders:
 * give them a name, an icon and the id of an action configured on the PC.
 */
export type Color = 'yellow' | 'red' | 'blue' | 'green' | 'violet';
export type StatId = 'cpuLoad' | 'gpuLoad' | 'gpuTemp' | 'cpuTemp' | 'memory' | 'fps' | 'focus';
export type ModeId = 'home' | 'code' | 'study' | 'games' | 'web';

export interface Slot {
  title: string;
  icon: IconName;
  color: Color;
  label?: string;
  note?: string;
  /** Id of an action configured on the PC. */
  action?: string;
  /** Starts the timer on the panel itself, no PC needed. */
  timer?: { kind: 'focus' | 'break'; minutes: number };
}

export interface Stat {
  stat: StatId;
  color: Color;
}

export interface Banner {
  lines: [string, string];
  text: string;
  button: string;
  goTo?: ModeId;
  action?: string;
}

export type Lower =
  | { kind: 'chart'; title: string; period: string; source: 'cpuPercent' | 'gpuTemp' | 'focusWeek'; max: number; unit: string; side: 'mixer' | 'tasks' }
  | { kind: 'lists'; left: { title: string; slots: Slot[] }; right: { title: string; empty: string } };

export interface Mode {
  id: ModeId;
  name: string;
  icon: IconName;
  banner: Banner;
  cards: (Slot | Stat)[];
  lower: Lower;
}

const empty = (n: number, color: Color): Slot => ({ title: `Кнопка ${n}`, icon: 'plus', color });
const emptyCards = (): Slot[] => [empty(1, 'green'), empty(2, 'yellow'), empty(3, 'blue'), empty(4, 'red')];
const emptyRows = (): Slot[] => [empty(5, 'red'), empty(6, 'blue'), empty(7, 'green'), empty(8, 'yellow')];

export const quickButton: Slot = { title: 'Быстрая\nкнопка', icon: 'star-four', color: 'red' };

export const modes: Mode[] = [
  {
    id: 'home',
    name: 'Главная',
    icon: 'house',
    banner: { lines: ['Главное', 'событие'], text: 'Здесь будет самое важное сейчас', button: 'Перейти\nк коду', goTo: 'code' },
    cards: [
      { stat: 'cpuLoad', color: 'yellow' },
      { stat: 'gpuLoad', color: 'blue' },
      { stat: 'memory', color: 'green' },
      { stat: 'focus', color: 'red' }
    ],
    lower: { kind: 'chart', title: 'Нагрузка процессора', period: '10 минут', source: 'cpuPercent', max: 100, unit: '%', side: 'mixer' }
  },
  {
    id: 'code',
    name: 'Код',
    icon: 'code',
    banner: { lines: ['Экран', 'для кода'], text: 'Кнопки назначим позже', button: 'Главная\nкнопка' },
    cards: emptyCards(),
    lower: { kind: 'lists', left: { title: 'Проекты', slots: emptyRows() }, right: { title: 'События', empty: 'Пока пусто. Сюда придут сообщения от программ.' } }
  },
  {
    id: 'study',
    name: 'Учёба',
    icon: 'graduation-cap',
    banner: { lines: ['Экран', 'для учёбы'], text: 'Таймер уже работает, кнопки позже', button: 'Главная\nкнопка' },
    cards: [
      { title: '25 мин', label: 'Работа', note: 'запустить фокус', icon: 'timer', color: 'red', timer: { kind: 'focus', minutes: 25 } },
      { title: '5 мин', label: 'Отдых', note: 'короткий перерыв', icon: 'coffee', color: 'green', timer: { kind: 'break', minutes: 5 } },
      empty(1, 'yellow'),
      empty(2, 'blue')
    ],
    lower: { kind: 'chart', title: 'Фокус за неделю', period: 'часы', source: 'focusWeek', max: 6, unit: '', side: 'tasks' }
  },
  {
    id: 'games',
    name: 'Игры',
    icon: 'game-controller',
    banner: { lines: ['Экран', 'для игр'], text: 'Показатели компьютера и громкость', button: 'Главная\nкнопка' },
    cards: [
      { stat: 'gpuLoad', color: 'green' },
      { stat: 'gpuTemp', color: 'red' },
      { stat: 'cpuLoad', color: 'blue' },
      { stat: 'memory', color: 'yellow' }
    ],
    lower: { kind: 'chart', title: 'Температура видеокарты', period: '10 минут', source: 'gpuTemp', max: 90, unit: '°', side: 'mixer' }
  },
  {
    id: 'web',
    name: 'Браузер',
    icon: 'globe',
    banner: { lines: ['Экран', 'для браузера'], text: 'Кнопки назначим позже', button: 'Главная\nкнопка' },
    cards: emptyCards(),
    lower: { kind: 'lists', left: { title: 'Наборы вкладок', slots: emptyRows() }, right: { title: 'Закрытые недавно', empty: 'Пока пусто. Сюда придут закрытые вкладки.' } }
  }
];
