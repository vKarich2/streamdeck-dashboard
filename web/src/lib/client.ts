// Shapes from docs/PROTOCOL.md. A missing topic or a null field means "no data" and is shown as a dash.
type Maybe<T> = T | null | undefined;

export interface PcState {
  media?: Maybe<{ title?: Maybe<string>; artist?: Maybe<string>; playing?: boolean; positionSec?: Maybe<number>; durationSec?: Maybe<number>; positionAtMs?: Maybe<number>; source?: string }>;
  volume?: Maybe<{ level: number; muted: boolean }>;
  activeApp?: Maybe<{ name: string }>;
  system?: Maybe<{ cpuPercent?: Maybe<number>; cpuTemp?: Maybe<number>; gpuPercent?: Maybe<number>; gpuTemp?: Maybe<number>; ramUsedGb?: Maybe<number>; ramTotalGb?: Maybe<number> }>;
  volumes?: Maybe<{ id: string; name: string; level: number }[]>;
  mic?: Maybe<{ on: boolean }>;
  weather?: Maybe<{ temp: number; text: string; nightTemp?: Maybe<number> }>;

  // Not in the protocol yet, only the demo fills these.
  fps?: number;
  history?: { cpuPercent: number[]; gpuTemp: number[] };
  focus?: { todayMinutes: number; goalMinutes: number; weekHours: number[]; tasks: { name: string; percent: number; due: string }[] };
}

export interface Snapshot {
  status: 'demo' | 'pairing' | 'connecting' | 'online';
  /** Ids the PC accepts right now. Buttons with any other id are inactive. */
  actions: string[];
  state: PcState;
  /** PC clock minus tablet clock, ms. */
  clockOffset: number;
}

export interface Result {
  ok: boolean;
  message: string;
}

/** The only door between the interface and the PC. */
export interface PanelClient {
  /** Calls the listener at once and on every change. Returns a function that closes the connection. */
  connect(listener: (snapshot: Snapshot) => void): () => void;
  run(action: string): Promise<Result>;
  pair(code: string): Promise<Result>;
  /** Volume of the whole PC, 0–100. */
  setMasterVolume(level: number): Promise<Result>;
  /** Volume of one program. Missing until the PC app supports it. */
  setVolume?(id: string, level: number): void;
}
