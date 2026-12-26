<script lang="ts">
  import { onMount } from 'svelte';
  import Card from './lib/Card.svelte';
  import Chart from './lib/Chart.svelte';
  import CityPicker from './lib/CityPicker.svelte';
  import type { Result, Snapshot } from './lib/client';
  import { createDemoClient } from './lib/demo';
  import { clock, dayMonth, minutesSeconds, readStat, readWeather, weekday } from './lib/format';
  import Icon from './lib/Icon.svelte';
  import { icons } from './lib/icons';
  import { modes, quickButton, type Color, type ModeId, type Slot } from './lib/layout';
  import Pairing from './lib/Pairing.svelte';
  import Player from './lib/Player.svelte';
  import { createSocketClient } from './lib/socket';
  import { latestOnly } from './lib/volume';
  import { newTimer, pause, secondsLeft, start } from './lib/timer';

  const client = /[?&]demo\b/.test(location.search) ? createDemoClient() : createSocketClient();
  const barColors: Color[] = ['red', 'blue', 'yellow', 'violet'];

  let link = $state.raw<Snapshot>({ status: 'connecting', actions: [], state: {}, clockOffset: 0 });
  let modeId = $state<ModeId>('home');
  let night = $state(localStorage.getItem('night') === '1');
  let auto = $state(false);
  let notice = $state.raw<{ ok: boolean; message: string } | null>(null);
  let now = $state.raw(new Date());
  let timer = $state.raw(newTimer('focus', 25));
  let scale = $state(1);
  let choosingCity = $state(false);

  const pc = $derived(link.state);
  const weather = $derived(readWeather(pc.weather));
  const pcStatus = $derived.by(() => {
    if (link.status === 'demo') return 'Шаблон: данные для примера';
    if (link.status === 'online') return pc.activeApp?.name ?? 'Компьютер подключён';
    return link.status === 'pairing' ? 'Планшет не подключён' : 'Подключаюсь к компьютеру';
  });
  const modeIndex = $derived(modes.findIndex((m) => m.id === modeId));
  const mode = $derived(modes[modeIndex]);
  const lower = $derived(mode.lower);
  const left = $derived(secondsLeft(timer, now.getTime()));
  const running = $derived(timer.endsAt !== null && left > 0);
  const timerText = $derived.by(() => {
    if (left === 0) return timer.kind === 'focus' ? 'Готово. Пора отдохнуть.' : 'Перерыв закончился.';
    if (running) return timer.kind === 'focus' ? 'Работаем, не отвлекаемся.' : 'Отдыхаем.';
    return 'Таймер стоит. Запустить?';
  });

  const values = $derived.by(() => {
    if (lower.kind !== 'chart') return [];
    if (lower.source === 'focusWeek') return pc.focus?.weekHours ?? [];
    return pc.history?.[lower.source] ?? [];
  });
  // Ten minutes, one point per 10 seconds.
  const slots = $derived(lower.kind === 'chart' && lower.source === 'focusWeek' ? undefined : 61);
  const ticks = $derived.by(() => {
    const day = 86_400_000;
    const week = lower.kind === 'chart' && lower.source === 'focusWeek';
    const at = (msAgo: number) => new Date(now.getTime() - msAgo);
    if (week) return [6, 4, 2, 0].map((n) => ['вс', 'пн', 'вт', 'ср', 'чт', 'пт', 'сб'][at(n * day).getDay()]);
    return [10, 7, 3, 0].map((n) => clock(at(n * 60_000)));
  });

  $effect(() => {
    document.documentElement.className = night ? 'night' : '';
    localStorage.setItem('night', night ? '1' : '0');
  });

  onMount(() => {
    const fit = () => (scale = Math.min(window.innerWidth / 1024, window.innerHeight / 768));
    fit();
    window.addEventListener('resize', fit);
    const tick = setInterval(() => (now = new Date()), 1000);
    const disconnect = client.connect((snapshot) => (link = snapshot));
    return () => {
      window.removeEventListener('resize', fit);
      clearInterval(tick);
      disconnect();
    };
  });

  let noticeTimeout = 0;
  function show(message: string, ok = true) {
    window.clearTimeout(noticeTimeout);
    notice = { ok, message };
    noticeTimeout = window.setTimeout(() => (notice = null), 1800);
  }

  const can = (action: string) => link.actions.indexOf(action) >= 0;

  async function run(action: string) {
    const result: Result = await client.run(action);
    show(result.message, result.ok);
  }

  const setLevel = latestOnly(async (level: number) => {
    const result = await client.setMasterVolume(level);
    if (!result.ok) show(result.message, false);
  });

  function press(slot: Pick<Slot, 'action' | 'timer'> & { title: string }) {
    if (slot.timer) {
      now = new Date();
      timer = start(newTimer(slot.timer.kind, slot.timer.minutes), now.getTime());
    } else if (slot.action) {
      run(slot.action);
    } else {
      show(`${slot.title.replace('\n', ' ')}: ещё не назначена`, false);
    }
  }

  const blocked = (action?: string) => !!action && !can(action);

  function pressBanner() {
    const { goTo, action, button } = mode.banner;
    if (goTo) modeId = goTo;
    else press({ title: button, action });
  }

  // shortcut: only the switch itself works, connect it when the PC app reports activeApp.
  function toggleAuto() {
    auto = !auto;
    show('Переключение по программе появится позже', false);
  }

  function toggleTimer() {
    now = new Date();
    if (running) timer = pause(timer, now.getTime());
    else timer = start(left === 0 ? newTimer(timer.kind, timer.kind === 'focus' ? 25 : 5) : timer, now.getTime());
  }

  const burst = Array.from({ length: 16 }, (_, i) => {
    const r = i % 2 ? 21 : 49;
    const a = (Math.PI * i) / 8;
    return `${(r * Math.sin(a)).toFixed(1)},${(-r * Math.cos(a)).toFixed(1)}`;
  }).join(' ');
</script>

<div class={['stage', { scaled: scale !== 1 }]} style:transform={scale === 1 ? null : `translate(-50%, -50%) scale(${scale})`}>
  <header>
    <span class="logo"><Icon name="squares-four" size={28} /></span>
    <h1>Dashboard</h1>
    <div class={['pill', { ok: notice?.ok, bad: notice && !notice.ok }]} role="status">
      <Icon name={notice?.ok ? 'paper-plane-right' : 'monitor'} size={22} />
      <span class="cut">{notice?.message ?? pcStatus}</span>
    </div>
    <button class="flat round" type="button" aria-label="Ночная тема" aria-pressed={night} onclick={() => (night = !night)}>
      <span class="press"><Icon name={night ? 'sun' : 'moon'} size={28} /></span>
    </button>
    <div class="date">{weekday(now)}<br />{dayMonth(now)}</div>
    <time>{clock(now)}</time>
  </header>

  <nav class="box" aria-label="Режимы">
    <div class="tab" aria-hidden="true" style:transform="translateY({modeIndex * 54}px)"></div>
    <div class="modes">
      {#each modes as m (m.id)}
        <button class="flat" type="button" aria-current={m.id === modeId ? 'page' : undefined} onclick={() => (modeId = m.id)}>
          <Icon name={m.icon} size={28} /><span>{m.name}</span>
        </button>
      {/each}
    </div>
    <button class="flat auto" type="button" role="switch" aria-checked={auto} onclick={toggleAuto}>
      <span>Режим по<br />программе</span>
      <span class={['switch', { on: auto }]}><span class="knob"></span></span>
    </button>
    <button class="key quick" type="button" disabled={blocked(quickButton.action)} onclick={() => press(quickButton)}>
      <span class="key-shade"></span>
      <span class="key-face bg-red">
        <span class="quick-icon"><Icon name={quickButton.icon} /></span>
        <span class="quick-title">{quickButton.title}</span>
      </span>
    </button>
  </nav>

  <main>
    {#if link.status === 'pairing'}
      <Pairing {client} />
    {:else if choosingCity}
      <CityPicker {client} auto={pc.weather?.auto ?? true} rough={pc.weather?.rough ?? false} close={() => (choosingCity = false)} {show} />
    {:else}
      <section class="banner">
        <div class="banner-text">
          <h2>{mode.banner.lines[0]}<br /><span>{mode.banner.lines[1]}</span></h2>
          <p>{mode.banner.text}</p>
        </div>
        <svg class="banner-art" aria-hidden="true" width="280" height="140" viewBox="0 0 280 140">
          <path d="M8 128 L62 38 L140 18 L140 122 Z" fill="var(--blue)" />
          <g fill="#5CE1E6"><path d="M22 52l8 3-3 7-8-3z" /><path d="M40 28l6 6-5 5-6-6z" /><path d="M10 78l9-1 1 7-9 1z" /><path d="M50 12l5 7-6 4-5-7z" /></g>
          <g transform="translate(98 72) skewY(-9)">
            <rect x="-33" y="-31" width="72" height="72" rx="10" fill="#000" />
            <rect x="-38" y="-38" width="72" height="72" rx="10" fill="var(--red)" stroke="#000" stroke-width="3" />
            <path transform="translate(-26 -26) scale(0.1875)" fill="#F6F0E4" d={icons[mode.icon]} />
          </g>
          <path d="M146 26 L272 4 L272 116 L150 124 Z" fill="var(--yellow)" />
        </svg>
        <button class="flat banner-button" type="button" disabled={blocked(mode.banner.action)} onclick={pressBanner}>
          <span class="press"><span class="banner-go">{mode.banner.button}</span></span>
          <span class="banner-arrow"><Icon name="arrow-right" size={28} /></span>
        </button>
      </section>

      <section class="cards" aria-label="Кнопки и показатели">
        {#each mode.cards as card}
          {#if 'stat' in card}
            <Card color={card.color} {...readStat(card.stat, pc)} />
          {:else}
            <Card icon={card.icon} color={card.color} label={card.label ?? 'Свободно'} value={card.title} note={card.note ?? 'не назначена'} disabled={blocked(card.action)} onclick={() => press(card)} />
          {/if}
        {/each}
      </section>
    {/if}

    {#if lower.kind === 'chart'}
      <section class="box lower chart-box">
        <h2 class="chart-title">{lower.title}</h2>
        <div class="chart-period">{lower.period}</div>
        <Chart title={lower.title} {values} {slots} max={lower.max} unit={lower.unit} {ticks} />
        <div class="divider"></div>
        <div class="bars">
          {#if lower.side === 'mixer'}
            <h3>Громкость</h3>
            {#each (pc.volumes ?? []).slice(0, 4) as app, i (app.id)}
              <label class="bar">
                <span class="bar-text"><span class="cut">{app.name}</span><span>{app.level}%</span></span>
                {#if client.setVolume}
                  <input type="range" min="0" max="100" value={app.level} oninput={(e) => client.setVolume?.(app.id, +e.currentTarget.value)} />
                {/if}
                <span class="bar-track"><span class={['bar-fill', `bg-${barColors[i]}`, { grip: client.setVolume }]} style:width="{app.level}%"></span></span>
              </label>
            {:else}
              <p>Нет данных</p>
            {/each}
          {:else}
            <h3>Сделано</h3>
            {#each (pc.focus?.tasks ?? []).slice(0, 4) as task, i}
              <div class="bar">
                <span class="bar-text"><span class="cut">{task.name}</span><span>{task.due}</span></span>
                <span class="bar-track"><span class="bar-fill bg-{barColors[i]}" style:width="{task.percent}%"></span></span>
              </div>
            {:else}
              <p>Пока пусто</p>
            {/each}
          {/if}
        </div>
      </section>
    {:else}
      <section class="box lower list-left">
        <h2 class="list-title">{lower.left.title}</h2>
        {#each lower.left.slots as slot, i}
          <button class="flat row" type="button" disabled={blocked(slot.action)} onclick={() => press(slot)}>
            <span class="row-number">{i + 1}</span>
            <span class="press row-icon bg-{slot.color}"><Icon name={slot.icon} size={23} /></span>
            <span class="row-text">
              <span><b>{slot.title}</b><br />{slot.note ?? 'не назначена'}</span>
              <Icon name="arrow-right" size={18} />
            </span>
          </button>
        {/each}
      </section>
      <section class="box lower list-right">
        <h2 class="list-title">{lower.right.title}</h2>
        <p>{lower.right.empty}</p>
      </section>
    {/if}
  </main>

  <Player media={pc.media} cover={pc.cover} volume={pc.volume} {setLevel} pcNow={now.getTime() + link.clockOffset} {can} {run} />

  <section class="box computer bg-yellow">
    <h2 class="small-title">Компьютер</h2>
    <button class="flat tool" type="button" disabled={!can('mic.toggle')} onclick={() => run('mic.toggle')}>
      <span class="press ink-box tool-icon"><Icon name={pc.mic?.on === false ? 'microphone-slash' : 'microphone'} size={23} /></span>
      <span>{!pc.mic ? 'Микрофон' : pc.mic.on ? 'Микрофон включён' : 'Микрофон выключен'}</span>
    </button>
    <button class="flat tool" type="button" disabled={!can('screen.screenshot')} onclick={() => run('screen.screenshot')}>
      <span class="press ink-box tool-icon"><Icon name="camera" size={23} /></span><span>Снимок экрана</span>
    </button>
    <button class="flat tool" type="button" disabled={!can('pc.lock')} onclick={() => run('pc.lock')}>
      <span class="press ink-box tool-icon"><Icon name="lock" size={23} /></span><span>Заблокировать</span>
    </button>
  </section>

  <button class="key weather" type="button" disabled={link.status !== 'online' && link.status !== 'demo'} aria-label="Погода: {weather.city}, {weather.temp}, {weather.text}. Сменить город" onclick={() => (choosingCity = !choosingCity)}>
    <span class="key-shade"></span>
    <span class="key-face weather-face bg-blue">
      <span class="weather-temp">{weather.temp}</span>
      <span class="cut weather-text">{weather.text}</span>
      <span class="weather-city"><Icon name="map-pin" size={16} /><span class="cut">{weather.city}</span></span>
      {#if weather.icon}<span class="weather-icon"><Icon name={weather.icon} size={48} /></span>{/if}
    </span>
  </button>

  <section class="box focus bg-red" aria-label="Таймер">
    <svg aria-hidden="true" width="66" height="66" viewBox="-50 -50 100 100"><polygon fill="#050E18" points={burst} /></svg>
    <div class="focus-word">{timer.kind === 'focus' ? 'ФОКУС' : 'ОТДЫХ'} {minutesSeconds(left).padStart(5, '0')}</div>
    <div class="focus-text">{timerText}</div>
    <button class="flat" type="button" aria-label="Сбросить таймер" onclick={() => (timer = newTimer('focus', 25))}>
      <span class="press ink-box reset"><Icon name="arrow-counter-clockwise" size={26} /></span>
    </button>
    <button class="flat" type="button" onclick={toggleTimer}>
      <span class="press run">{running ? 'Пауза' : 'Запустить'}</span>
    </button>
  </section>
</div>
