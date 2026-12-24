<script lang="ts">
  import type { City, PanelClient } from './client';
  import Icon from './Icon.svelte';

  interface Props {
    client: PanelClient;
    /** The PC finds the city by itself now. */
    auto: boolean;
    /** The PC is not sure about the place. */
    rough: boolean;
    close: () => void;
    show: (message: string, ok?: boolean) => void;
  }
  let { client, auto, rough, close, show }: Props = $props();
  let query = $state('');
  let busy = $state(false);
  let found = $state.raw<City[] | null>(null);
  let answer = $state('');
  const hint = $derived(
    answer ||
      (found
        ? ''
        : auto && rough
          ? 'Компьютер знает место только примерно и может ошибиться на сотни километров. Так бывает, когда интернет раздаёт телефон. Найди свой город.'
          : 'Введи название. Или пусть компьютер определяет город сам: так погода сменится и в поездке.')
  );

  async function search(event: Event) {
    event.preventDefault();
    if (busy) return;
    // Hides the on-screen keyboard.
    (document.activeElement as HTMLElement | null)?.blur();
    busy = true;
    const result = await client.searchCity(query.trim());
    busy = false;
    found = result.ok ? (result.cities ?? []).slice(0, 4) : null;
    answer = !result.ok ? result.message : found?.length ? '' : 'Такого города не нашлось. Проверь название.';
  }

  async function choose(city: City | null) {
    if (busy) return;
    busy = true;
    const result = await client.setCity(city);
    busy = false;
    if (!result.ok) return show(result.message, false);
    show(city ? `Погода: ${city.name}` : 'Город определяет компьютер');
    close();
  }
</script>

<form class="box city" onsubmit={search}>
  <div class="city-head">
    <h2>Город для погоды</h2>
    <button class="flat" type="button" aria-label="Закрыть" onclick={close}><span class="press ink-box"><Icon name="x" /></span></button>
  </div>
  <div class="city-row">
    <input type="text" maxlength="100" autocomplete="off" aria-label="Название города" placeholder="Название города" bind:value={query} />
    <button class="key" type="submit" disabled={busy || query.trim().length < 2}>
      <span class="key-shade"></span><span class="key-face bg-green">Найти</span>
    </button>
    <button class="key wide" type="button" disabled={busy || auto} onclick={() => choose(null)}>
      <span class="key-shade"></span><span class="key-face bg-yellow">{auto ? 'Уже автоматически' : 'Автоматически'}</span>
    </button>
  </div>
  {#if found && found.length}
    <div class="city-found">
      {#each found as city}
        <button type="button" disabled={busy} onclick={() => choose(city)}>
          <span class="cut"><b>{city.name}</b></span>
          <span class="cut">{city.region}</span>
        </button>
      {/each}
    </div>
  {/if}
  <p role="status">{hint}</p>
  <p class="city-credit">Погода: Open-Meteo.com. Карта: © OpenStreetMap</p>
</form>
