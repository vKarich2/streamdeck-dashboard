// The window under the extension's icon. It only shows what worker.js knows and passes presses to it.
const PANEL = 'http://localhost:8787/';
const SPOTIFY = 'https://open.spotify.com/';

const byId = (id) => document.getElementById(id);
let goTo = null;
let seen = { position: null, at: 0 };

/** Returns the colour, the headline, the hint and what the big button does. */
function describe({ tabs, link, track, trackProblem, coverProblem }) {
  if (tabs === 0) return ['wait', 'Открой Spotify', 'Нужна открытая вкладка, даже если музыка играет на телефоне.', 'spotify'];
  if (link === 'busy') return ['bad', 'Занято другим браузером', 'Dashboard уже получает трек из другого браузера. Закрой Spotify там.', null];
  if (link === 'off') return ['bad', 'Dashboard не отвечает', 'Запусти программу на этом компьютере. Связь появится сама.', null];
  if (link !== 'on') return ['wait', 'Подключаюсь', 'Ищу Dashboard на этом компьютере.', null];
  if (!track) return ['wait', 'Включи музыку', `Здесь появится трек из Spotify. Если музыка уже играет, страница могла измениться (${trackProblem}).`, 'spotify'];
  return ['good', 'Трек передаётся', coverProblem ? `Обложку загрузить не удалось (${coverProblem}).` : 'Dashboard получает его из вкладки Spotify.', 'panel'];
}

function show(state) {
  const [color, headline, hint, button] = describe(state);
  byId('status').className = `box status ${color}`;
  setText('headline', headline);
  setText('hint', hint);
  goTo = button;
  byId('go').hidden = !button;
  setText('go-text', button === 'panel' ? 'Открыть панель' : 'Перейти в Spotify');

  const { track, cover } = state;
  byId('player').hidden = !track;
  if (!track) return;
  setText('title', track.title);
  setText('artist', track.artist);
  byId('cover').hidden = !cover;
  if (cover && byId('cover').src !== cover) byId('cover').src = cover;

  // Chrome slows down hidden tabs, so between the changes on the page the seconds are counted here.
  if (track.positionSec !== seen.position || !track.playing) seen = { position: track.positionSec, at: Date.now() };
  const { durationSec } = track;
  let position = track.positionSec;
  if (position !== null) position = Math.min(position + Math.floor((Date.now() - seen.at) / 1000), durationSec ?? Infinity);
  setText('time', position === null ? '' : durationSec === null ? clock(position) : `${clock(position)} из ${clock(durationSec)}`);
  byId('progress').style.width = position !== null && durationSec ? `${(position / durationSec) * 100}%` : '0';

  byId('play').setAttribute('aria-label', track.playing ? 'Пауза' : 'Играть');
  byId('play').querySelector('use').setAttribute('href', track.playing ? '#i-pause' : '#i-play');
}

/** Leaves unchanged text alone, or a screen reader would repeat the status every second. */
function setText(id, text) {
  if (byId(id).textContent !== text) byId(id).textContent = text;
}

const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;

async function refresh() {
  show(await chrome.runtime.sendMessage({ type: 'status' }));
}

for (const button of document.querySelectorAll('[data-command]')) {
  button.addEventListener('click', async () => {
    await chrome.runtime.sendMessage({ type: 'press', command: button.dataset.command });
    setTimeout(refresh, 250); // Spotify needs a moment to redraw its page.
  });
}

byId('go').addEventListener('click', async () => {
  const [tab] = goTo === 'spotify' ? await chrome.tabs.query({ url: `${SPOTIFY}*` }) : [];
  if (tab) {
    await chrome.tabs.update(tab.id, { active: true });
    await chrome.windows.update(tab.windowId, { focused: true });
  } else {
    await chrome.tabs.create({ url: goTo === 'spotify' ? SPOTIFY : PANEL });
  }
  window.close();
});

refresh();
setInterval(refresh, 1000);
