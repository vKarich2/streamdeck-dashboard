import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Snapshot } from './client';
import { createSocketClient } from './socket';

class FakeSocket {
  static all: FakeSocket[] = [];
  sent: any[] = [];
  onopen = () => {};
  onmessage = (_: { data: string }) => {};
  onclose = (_: { code: number }) => {};
  close = vi.fn();
  constructor(public url: string) {
    FakeSocket.all.push(this);
  }
  send(text: string) {
    this.sent.push(JSON.parse(text));
  }
  receive(message: object) {
    this.onmessage({ data: JSON.stringify(message) });
  }
}

const last = () => FakeSocket.all[FakeSocket.all.length - 1];
const welcome = { type: 'welcome', v: 1, nowMs: 5000, actions: [{ id: 'pc.lock', title: '' }], state: { mic: { on: true } } };
let storage: Record<string, string>;
let seen: Snapshot;

function online() {
  const client = createSocketClient();
  client.connect((snapshot) => (seen = snapshot));
  last().onopen();
  last().receive(welcome);
  return client;
}

beforeEach(() => {
  vi.useFakeTimers({ now: 1000 });
  storage = { token: 'secret' };
  FakeSocket.all = [];
  vi.stubGlobal('window', globalThis);
  vi.stubGlobal('location', { protocol: 'http:', host: 'pc:8787', reload: vi.fn() });
  vi.stubGlobal('localStorage', {
    getItem: (key: string) => storage[key] ?? null,
    setItem: (key: string, value: string) => (storage[key] = value),
    removeItem: (key: string) => delete storage[key]
  });
  vi.stubGlobal('WebSocket', FakeSocket);
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

test('says hello, takes the snapshot, merges changed topics', () => {
  online();
  expect(last().url).toBe('ws://pc:8787/ws');
  expect(last().sent[0]).toEqual({ type: 'hello', v: 1, token: 'secret' });
  expect(seen).toMatchObject({ status: 'online', actions: ['pc.lock'], clockOffset: 4000 });
  last().receive({ type: 'state', state: { media: null } });
  last().receive({ type: 'something new' });
  expect(seen.state).toEqual({ mic: { on: true }, media: null });
});

test('matches results to actions and reports errors', async () => {
  const client = online();
  const first = client.run('pc.lock');
  const second = client.run('nope');
  const [, a, b] = last().sent;
  expect(a).toMatchObject({ type: 'action', action: 'pc.lock' });
  last().receive({ type: 'result', id: b.id, ok: false, error: { code: 'unknown_action', message: 'Нет такого действия' } });
  last().receive({ type: 'result', id: a.id, ok: true });
  expect(await first).toMatchObject({ ok: true });
  expect(await second).toEqual({ ok: false, message: 'Нет такого действия' });
});

test('sends the volume of the whole PC', async () => {
  const client = online();
  const done = client.setMasterVolume(40);
  const [, sent] = last().sent;
  expect(sent).toMatchObject({ type: 'volume', target: 'master', level: 40 });
  last().receive({ type: 'result', id: sent.id, ok: true });
  expect((await done).ok).toBe(true);
});

test('searches and chooses a city', async () => {
  const client = online();
  const search = client.searchCity('Каз');
  expect(last().sent[1]).toMatchObject({ type: 'searchCity', query: 'Каз' });
  const city = { name: 'Казань', region: 'Татарстан', lat: 55.8, lon: 49.1 };
  last().receive({ type: 'result', id: last().sent[1].id, ok: true, cities: [city] });
  expect((await search).cities).toEqual([city]);
  client.setCity(null);
  expect(last().sent[2]).toMatchObject({ type: 'setCity', city: null });
});

test('a lost connection fails waiting actions, clears data and reconnects', async () => {
  const client = online();
  const action = client.run('pc.lock');
  last().onclose({ code: 1006 });
  expect((await action).ok).toBe(false);
  expect(seen).toMatchObject({ status: 'connecting', actions: [], state: {} });
  vi.advanceTimersByTime(1000);
  expect(FakeSocket.all).toHaveLength(2);
  last().onclose({ code: 1006 });
  vi.advanceTimersByTime(1999);
  expect(FakeSocket.all).toHaveLength(2);
  vi.advanceTimersByTime(1);
  expect(FakeSocket.all).toHaveLength(3);
});

test('25 seconds of silence counts as a dead connection, ping keeps it alive', () => {
  online();
  vi.advanceTimersByTime(20_000);
  last().receive({ type: 'ping' });
  vi.advanceTimersByTime(20_000);
  expect(seen.status).toBe('online');
  vi.advanceTimersByTime(5_000);
  expect(seen.status).toBe('connecting');
  expect(last().close).toHaveBeenCalled();
});

test('a revoked token goes back to pairing, a new code connects again', async () => {
  const client = online();
  last().onclose({ code: 4401 });
  expect(seen.status).toBe('pairing');
  expect(storage.token).toBeUndefined();
  vi.advanceTimersByTime(60_000);
  expect(FakeSocket.all).toHaveLength(1);

  vi.stubGlobal('fetch', async () => ({ ok: false, json: async () => ({ error: 'Код истёк' }) }));
  expect(await client.pair('000000')).toEqual({ ok: false, message: 'Код истёк' });
  vi.stubGlobal('fetch', async () => ({ ok: true, json: async () => ({ token: 'fresh' }) }));
  expect((await client.pair('123456')).ok).toBe(true);
  last().onopen();
  expect(last().sent[0].token).toBe('fresh');
});
