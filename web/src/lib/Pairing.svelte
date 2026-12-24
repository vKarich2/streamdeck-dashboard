<script lang="ts">
  import type { PanelClient } from './client';

  let { client }: { client: PanelClient } = $props();
  let code = $state('');
  let error = $state('');
  let busy = $state(false);

  async function submit(event: Event) {
    event.preventDefault();
    if (busy) return;
    busy = true;
    const result = await client.pair(code);
    busy = false;
    code = '';
    error = result.ok ? '' : result.message;
  }
</script>

<form class="box pairing" onsubmit={submit}>
  <h2>Подключи планшет</h2>
  <p>На компьютере открой меню значка Dashboard рядом с часами и нажми «Подключить планшет». Введи код, который появится.</p>
  <div class="pairing-row">
    <input type="text" inputmode="numeric" pattern="[0-9]*" maxlength="6" autocomplete="off" aria-label="Код из 6 цифр" placeholder="000000" bind:value={code} />
    <button class="key" type="submit" disabled={busy || !/^\d{6}$/.test(code)}>
      <span class="key-shade"></span>
      <span class="key-face bg-green">Подключить</span>
    </button>
  </div>
  <p class="pairing-error" role="alert">{error}</p>
</form>
