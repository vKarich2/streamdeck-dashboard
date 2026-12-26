import type { PanelClient, Snapshot } from './client';
import { trackPosition } from './format';

const names: Record<string, string> = {
  'media.playPause': 'пауза или продолжить',
  'media.previous': 'предыдущий трек',
  'media.next': 'следующий трек',
  'volume.mute': 'выключить или включить звук',
  'mic.toggle': 'микрофон',
  'screen.screenshot': 'снимок экрана',
  'pc.lock': 'блокировка'
};

const cover = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 84 84"><path fill="#FF5C5C" d="M0 0h84v84H0z"/><circle cx="42" cy="42" r="30" fill="#050E18"/><circle cx="42" cy="42" r="11" fill="#F9DB1F"/></svg>')}`;

/** Fills in the values between each pair, up to one point per 10 seconds as the PC sends. */
const smooth = (rough: number[]) =>
  rough.reduce<number[]>((all, to, i) => {
    if (i === 0) return [to];
    const from = rough[i - 1];
    return all.concat([1, 2, 3, 4, 5].map((n) => Math.round(from + ((to - from) * n) / 5)));
  }, []);

/** Made-up data and commands that do nothing on the PC. Opened with ?demo. */
export function createDemoClient(): PanelClient {
  let listener: (snapshot: Snapshot) => void = () => {};
  let snapshot: Snapshot = {
    status: 'demo',
    actions: Object.keys(names),
    clockOffset: 0,
    state: {
      media: { title: 'Название трека', artist: 'Исполнитель', playing: true, positionSec: 134, durationSec: 228, positionAtMs: Date.now(), source: 'pc' },
      cover,
      volume: { level: 64, muted: false },
      system: { cpuPercent: 48, cpuTemp: 61, gpuPercent: 32, gpuTemp: 54, ramUsedGb: 11.2, ramTotalGb: 32 },
      volumes: [
        { id: '1', name: 'Программа 1', level: 72 },
        { id: '2', name: 'Программа 2', level: 45 },
        { id: '3', name: 'Программа 3', level: 60 },
        { id: '4', name: 'Программа 4', level: 30 }
      ],
      mic: { on: true },
      weather: { temp: -3, text: 'Снег', nightTemp: -7, icon: 'snow', city: 'Мой город', auto: true },
      fps: 144,
      history: {
        cpuPercent: smooth([22, 31, 47, 39, 45, 36, 49, 61, 52, 57, 74, 63, 48]),
        gpuTemp: smooth([55, 58, 64, 69, 71, 70, 73, 75, 74, 76, 78, 66, 54])
      },
      focus: {
        todayMinutes: 160,
        goalMinutes: 240,
        weekHours: [2.1, 3.2, 2.6, 4.1, 3.4, 1.2, 2.7],
        tasks: [
          { name: 'Предмет 1', percent: 80, due: 'завтра' },
          { name: 'Предмет 2', percent: 45, due: '28 дек' },
          { name: 'Предмет 3', percent: 30, due: '30 дек' },
          { name: 'Предмет 4', percent: 10, due: '12 янв' }
        ]
      }
    }
  };

  function update(patch: Snapshot['state']) {
    snapshot = { ...snapshot, state: { ...snapshot.state, ...patch } };
    listener(snapshot);
  }

  return {
    connect(next) {
      listener = next;
      listener(snapshot);
      return () => (listener = () => {});
    },
    async run(action) {
      const { media, mic, volume } = snapshot.state;
      if (action === 'mic.toggle') update({ mic: { on: !mic?.on } });
      if (action === 'volume.mute' && volume) update({ volume: { ...volume, muted: !volume.muted } });
      if (action === 'media.playPause' && media) {
        const positionSec = trackPosition(media, Date.now());
        update({ media: { ...media, playing: !media.playing, positionSec, positionAtMs: Date.now() } });
      }
      return { ok: true, message: `Демо: ${names[action] ?? action}` };
    },
    async searchCity(query) {
      return { ok: true, message: 'Демо', cities: [1, 2].map((n) => ({ name: query, region: `Область ${n}`, lat: n, lon: n })) };
    },
    async setCity(city) {
      const { weather } = snapshot.state;
      if (weather) update({ weather: { ...weather, city: city ? city.name : 'Мой город', auto: !city } });
      return { ok: true, message: 'Демо' };
    },
    async pair() {
      return { ok: true, message: 'Демо' };
    },
    async setMasterVolume(level) {
      update({ volume: { level, muted: false } });
      return { ok: true, message: 'Демо' };
    },
    setVolume(id, level) {
      update({ volumes: snapshot.state.volumes?.map((app) => (app.id === id ? { ...app, level } : app)) });
    }
  };
}
