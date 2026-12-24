<script lang="ts">
  import type { PcState } from './client';
  import Icon from './Icon.svelte';
  import { levelAt } from './volume';

  interface Props {
    volume: PcState['volume'];
    canMute: boolean;
    mute: () => void;
    setLevel: (level: number) => void;
  }
  let { volume, canMute, mute, setLevel }: Props = $props();

  /** Where the finger is. The PC reports back with a delay, and the bar must not jump to the old value. */
  let held = $state.raw<number | null>(null);
  let release = 0;

  const level = $derived(held ?? volume?.level ?? 0);
  const silent = $derived(!!volume && ((volume.muted && held === null) || level === 0));

  function hold(next: number) {
    window.clearTimeout(release);
    if (next === held) return;
    held = next;
    setLevel(next);
  }

  function letGo() {
    window.clearTimeout(release);
    release = window.setTimeout(() => (held = null), 1000);
  }

  // Safari 12 moves a range input only by its thumb. Here a touch anywhere on the bar sets the level.
  // Listeners are added by hand because Svelte makes touch ones passive, which forbids preventDefault.
  function touch(node: HTMLElement) {
    const move = (event: TouchEvent) => {
      if (!volume) return;
      event.preventDefault();
      const { left, width } = node.getBoundingClientRect();
      hold(levelAt(event.touches[0].clientX, left, width));
    };
    node.addEventListener('touchstart', move, { passive: false });
    node.addEventListener('touchmove', move, { passive: false });
    node.addEventListener('touchend', letGo);
    node.addEventListener('touchcancel', letGo);
  }
</script>

<div class="volume">
  <button class="flat" type="button" aria-label={volume?.muted ? 'Включить звук' : 'Выключить звук'} disabled={!volume || !canMute} onclick={mute}>
    <span class={['press ink-box mute', { silent }]}><Icon name={silent ? 'speaker-slash' : 'speaker-high'} size={22} /></span>
  </button>
  <div class="volume-bar" {@attach touch}>
    <input
      type="range"
      min="0"
      max="100"
      aria-label="Громкость компьютера"
      disabled={!volume}
      value={level}
      oninput={(e) => {
        hold(+e.currentTarget.value);
        letGo();
      }}
    />
    <span class="bar-track">
      {#if volume}<span class={['bar-fill grip', silent ? 'bg-silent' : 'bg-green']} style:width="{level}%"></span>{/if}
    </span>
  </div>
  <span class="volume-value">{volume ? level : '–'}</span>
</div>
