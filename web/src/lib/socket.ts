import type { PanelClient, Result, Snapshot } from './client';

const TOKEN = 'token';
const RETRY_SECONDS = [1, 2, 5, 10];
const SILENCE_MS = 25_000;
const RESULT_MS = 15_000;
const OFFLINE: Result = { ok: false, message: 'Нет связи с компьютером' };

export function createSocketClient(): PanelClient {
  let socket: WebSocket | null = null;
  let snapshot: Snapshot = { status: 'connecting', actions: [], state: {}, clockOffset: 0 };
  let listener: (snapshot: Snapshot) => void = () => {};
  let retry = 0;
  let nextId = 0;
  let retryTimer = 0;
  let silenceTimer = 0;
  const waiting = new Map<string, (result: Result) => void>();

  function set(patch: Partial<Snapshot>) {
    snapshot = { ...snapshot, ...patch };
    listener(snapshot);
  }

  function resetSilence(current: WebSocket) {
    window.clearTimeout(silenceTimer);
    silenceTimer = window.setTimeout(() => drop(current, 0), SILENCE_MS);
  }

  /** Called once per socket, either by its close event or when it goes silent. */
  function drop(current: WebSocket, code: number) {
    if (socket !== current) return;
    socket = null;
    window.clearTimeout(silenceTimer);
    current.close();
    waiting.forEach((resolve) => resolve(OFFLINE));
    waiting.clear();

    // Old numbers would look live, so an offline panel shows dashes.
    if (code === 4401) {
      localStorage.removeItem(TOKEN);
      set({ status: 'pairing', actions: [], state: {} });
      return;
    }
    set({ status: 'connecting', actions: [], state: {} });
    const seconds = RETRY_SECONDS[Math.min(retry++, RETRY_SECONDS.length - 1)];
    // 4402: the PC app was updated and this page is from the old version.
    if (code === 4402) retryTimer = window.setTimeout(() => location.reload(), 10_000);
    else retryTimer = window.setTimeout(open, seconds * 1000);
  }

  function receive(message: any) {
    if (message.type === 'welcome') {
      retry = 0;
      set({
        status: 'online',
        actions: message.actions.map((action: { id: string }) => action.id),
        state: message.state,
        clockOffset: message.nowMs - Date.now()
      });
    } else if (message.type === 'state') {
      set({ state: { ...snapshot.state, ...message.state } });
    } else if (message.type === 'result') {
      waiting.get(message.id)?.({
        ok: message.ok,
        message: message.ok ? 'Готово' : (message.error?.message ?? 'Не получилось'),
        cities: message.cities
      });
      waiting.delete(message.id);
    }
  }

  function open() {
    const token = localStorage.getItem(TOKEN);
    if (!token) return set({ status: 'pairing' });
    set({ status: 'connecting' });
    const current = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws`);
    socket = current;
    resetSilence(current);
    current.onopen = () => current.send(JSON.stringify({ type: 'hello', v: 1, token }));
    current.onmessage = (event) => {
      if (socket !== current) return;
      resetSilence(current);
      receive(JSON.parse(event.data));
    };
    current.onclose = (event) => drop(current, event.code);
  }

  /** Sends a command and waits for its result. */
  function request(message: object): Promise<Result> {
    if (!socket || snapshot.status !== 'online') return Promise.resolve(OFFLINE);
    const id = String(++nextId);
    socket.send(JSON.stringify({ ...message, id }));
    return new Promise((resolve) => {
      const timeout = window.setTimeout(() => {
        waiting.delete(id);
        resolve({ ok: false, message: 'Компьютер не ответил' });
      }, RESULT_MS);
      waiting.set(id, (result) => {
        window.clearTimeout(timeout);
        resolve(result);
      });
    });
  }

  return {
    connect(next) {
      listener = next;
      open();
      return () => {
        const current = socket;
        socket = null;
        listener = () => {};
        window.clearTimeout(retryTimer);
        window.clearTimeout(silenceTimer);
        current?.close();
      };
    },
    run: (action) => request({ type: 'action', action }),
    setMasterVolume: (level) => request({ type: 'volume', target: 'master', level }),
    searchCity: (query) => request({ type: 'searchCity', query }),
    setCity: (city) => request({ type: 'setCity', city }),
    async pair(code) {
      try {
        const response = await fetch('/api/pair', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ code })
        });
        const body = await response.json();
        if (!response.ok) return { ok: false, message: body.error ?? 'Код не подошёл' };
        localStorage.setItem(TOKEN, body.token);
      } catch {
        return OFFLINE;
      }
      open();
      return { ok: true, message: 'Планшет подключён' };
    }
  };
}
