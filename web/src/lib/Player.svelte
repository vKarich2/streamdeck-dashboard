<script lang="ts">
  import type { PcState } from './client';
  import { minutesSeconds, trackPosition } from './format';
  import Icon from './Icon.svelte';
  import Volume from './Volume.svelte';

  interface Props {
    media: PcState['media'];
    volume: PcState['volume'];
    setLevel: (level: number) => void;
    /** Current time by the PC clock, ms. */
    pcNow: number;
    can: (action: string) => boolean;
    run: (action: string) => void;
  }
  let { media, volume, setLevel, pcNow, can, run }: Props = $props();

  const position = $derived(media ? trackPosition(media, pcNow) : null);
  const played = $derived(position !== null && media?.durationSec ? (position / media.durationSec) * 100 : 0);
  const note = $derived.by(() => {
    if (!media) return 'Включи музыку';
    const time = position === null ? '' : media.durationSec == null ? minutesSeconds(position) : `${minutesSeconds(position)} из ${minutesSeconds(media.durationSec)}`;
    return [media.artist, time].filter(Boolean).join(', ');
  });
</script>

<section class="box player">
  <h2 class="small-title">{media?.source === 'phone' ? 'Играет на телефоне' : 'Сейчас играет'}</h2>
  <svg class="cover" aria-hidden="true" width="180" height="42" viewBox="0 7 180 42">
    <path d="M118 10h16a6 6 0 010 9h-24a5 5 0 018-9z" fill="#fff" />
    <circle cx="150" cy="24" r="13" fill="#F9DB1F" />
    <g stroke="#050E18" stroke-width="2.5" stroke-linejoin="round">
      <path d="M100 62L146 20L186 58V70H96Z" fill="#FF9F1C" />
      <path d="M-6 66L34 18L62 46L84 26L126 66Z" fill="#169C5B" />
      <path d="M34 18L22 33L33 38L42 31L47 32Z" fill="#F6F0E4" />
      <path d="M-4 60H184V90H-4Z" fill="#2F80FF" />
      <path d="M12 72h34M70 68h44M96 77h50" stroke="#F6F0E4" fill="none" />
      <path d="M150 70L160 38L170 70ZM164 74L173 46L184 74Z" fill="#0B5D3B" />
    </g>
  </svg>
  <div class="track">
    <div class="cut track-title">{media ? media.title || 'Без названия' : 'Ничего не играет'}</div>
    <div class="cut track-note">
      {note}
    </div>
    <div class="progress" aria-hidden="true"><span style:width="{played}%"></span></div>
  </div>
  <div class="player-buttons">
    <button class="flat" type="button" aria-label="Предыдущий трек" disabled={!can('media.previous')} onclick={() => run('media.previous')}>
      <span class="press ink-box"><Icon name="skip-back" /></span>
    </button>
    <button class="flat" type="button" aria-label={media?.playing ? 'Пауза' : 'Играть'} disabled={!can('media.playPause')} onclick={() => run('media.playPause')}>
      <span class="press ink-box wide"><Icon name={media?.playing ? 'pause' : 'play'} /></span>
    </button>
    <button class="flat" type="button" aria-label="Следующий трек" disabled={!can('media.next')} onclick={() => run('media.next')}>
      <span class="press ink-box"><Icon name="skip-forward" /></span>
    </button>
  </div>
  <Volume {volume} canMute={can('volume.mute')} mute={() => run('volume.mute')} {setLevel} />
</section>
