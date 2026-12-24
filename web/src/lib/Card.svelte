<script lang="ts">
  import Icon from './Icon.svelte';
  import type { IconName } from './icons';
  import type { Color } from './layout';

  interface Props {
    icon: IconName;
    color: Color;
    label: string;
    value: string;
    note: string;
    disabled?: boolean;
    onclick?: () => void;
  }
  let { icon, color, label, value, note, disabled = false, onclick }: Props = $props();
</script>

{#snippet content()}
  <span class="card-icon ink-{color}"><Icon name={icon} size={21} /></span>
  <span class="card-label">{label}</span>
  <span class={['card-value', { long: value.length > 7 }]}>{value}</span>
  <span class="card-note">{note}</span>
{/snippet}

{#if onclick}
  <button class="key" type="button" {disabled} {onclick}>
    <span class="key-shade"></span>
    <span class="key-face card bg-{color}">{@render content()}</span>
  </button>
{:else}
  <div class="box card bg-{color}">{@render content()}</div>
{/if}
