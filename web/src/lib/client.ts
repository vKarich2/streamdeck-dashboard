// Shapes from docs/PROTOCOL.md. A missing topic or a null field means "no data" and is shown as a dash.
type Maybe<T> = T | null | undefined;

export interface PcState {
  media?: Maybe<{ title?: Maybe<string>; artist?: Maybe<string>; playing?: boolean; positionSec?: Maybe<number>; durationSec?: Maybe<number>; positionAtMs?: Maybe<number>; source?: string }>;
  /** A data URL. */
  cover?: Maybe<string>;
  volume?: Maybe<{ level: number; muted: boolean }>;
  activeApp?: Maybe<{ name: string }>;
  system?: Maybe<{ cpuPercent?: Maybe<number>; cpuTemp?: Maybe<number>; gpuPercent?: Maybe<number>; gpuTemp?: Maybe<number>; ramUsedGb?: Maybe<number>; ramTotalGb?: Maybe<number> }>;
  volumes?: Maybe<{ id: string; name: string; level: number }[]>;
  mic?: Maybe<{ on: boolean }>;
  /** Last 10 minutes, one point per 10 seconds, oldest first. */
  history?: Maybe<{ cpuPercent: (number | null)[]; gpuTemp: (number | null)[] }>;
  weather?: Maybe<{ temp?: Maybe<number>; text: string; nightTemp?: Maybe<number>; icon?: Maybe<string>; city?: Maybe<string>; auto?: boolean; rough?: boolean }>;

  // Not in the protocol yet, only the demo fills these.
  fps?: number;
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

export interface City {
  name: string;
  /** Tells apart places with the same name. */
  region?: Maybe<string>;
  lat: number;
  lon: number;
}

export interface Result {
  ok: boolean;
  message: string;
  /** Only in the answer to searchCity. */
  cities?: City[];
}

/** The only door between the interface and the PC. */
export interface PanelClient {
  /** Calls the listener at once and on every change. Returns a function that closes the connection. */
  connect(listener: (snapshot: Snapshot) => void): () => void;
  run(action: string): Promise<Result>;
  searchCity(query: string): Promise<Result>;
  /** Null means: follow the location of the PC. */
  setCity(city: City | null): Promise<Result>;
  pair(code: string): Promise<Result>;
  /** Volume of the whole PC, 0–100. */
  setMasterVolume(level: number): Promise<Result>;
  /** Volume of one program. Missing until the PC app supports it. */
  setVolume?(id: string, level: number): void;
}
