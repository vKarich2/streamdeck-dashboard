import { press, readPlayer } from './page.js';

// The port from settings.json of the PC app. Protocol: docs/PROTOCOL.md.
const ADDRESS = 'ws://127.0.0.1:8787/browser';
const SPOTIFY = 'https://open.spotify.com/*';
const COVER_SIDE = 168;
const COVER_RETRY_MS = 10_000;

let socket = null;
let tabId = null;
let coverUrl = null;
let coverRetryAt = 0;
let coverProblem = null;
let reading = false;

// Chrome stops this worker when it is idle. Messages from the PC app every second keep it running,
// and the alarm wakes it up to look for the app and for a Spotify tab.
chrome.runtime.onInstalled.addListener(connect);
chrome.runtime.onStartup.addListener(connect);
chrome.alarms.create('connect', { periodInMinutes: 0.5 });
chrome.alarms.onAlarm.addListener(connect);
connect();

async function connect() {
  if (socket) return;
  const tabs = await chrome.tabs.query({ url: SPOTIFY });
  if (socket || tabs.length === 0) return;
  const opened = (socket = new WebSocket(ADDRESS));
  coverUrl = null;
  coverRetryAt = 0;
  opened.onopen = () => show('', 'Dashboard: подключено');
  opened.onclose = () => {
    if (socket === opened) socket = null;
    show('off', 'Dashboard не отвечает. Запусти программу');
  };
  opened.onmessage = ({ data }) => {
    const message = JSON.parse(data);
    if (message.type === 'read') read(opened);
    else if (message.type === 'command' && tabId !== null) inTab(tabId, press, message.command);
  };
}

async function inTab(id, func, ...args) {
  try {
    const [answer] = await chrome.scripting.executeScript({ target: { tabId: id }, func, args });
    return answer?.result ?? null;
  } catch {
    return null; // The tab is closed, still loading or asleep.
  }
}

async function read(to) {
  if (reading) return;
  reading = true;
  try {
    const tabs = await chrome.tabs.query({ url: SPOTIFY });
    if (tabs.length === 0) return to.close();
    let player = null;
    let problem = 'page not readable';
    for (const { id } of tabs) {
      player = await inTab(id, readPlayer);
      if (!player?.track) {
        problem = player?.problem ?? problem;
        player = null;
        continue;
      }
      if (tabId !== id) chrome.tabs.update(id, { autoDiscardable: false }); // Or Chrome unloads it to save memory.
      tabId = id;
      break;
    }
    send(to, player ? { type: 'track', track: player.track } : { type: 'track', track: null, problem });
    const url = player?.cover ?? null;
    if (!player) show('?', `В Spotify нет трека или страница изменилась (${problem})`);
    else show(coverProblem ? 'img' : '', coverProblem ? `Нет обложки: ${coverProblem}` : 'Dashboard: трек передаётся');
    if (url === coverUrl && Date.now() < coverRetryAt) return;
    if (url !== coverUrl) send(to, { type: 'cover', cover: null, problem: 'loading' });
    coverUrl = url;
    const answer = url ? await loadCover(url) : { cover: null, problem: 'no image on the page' };
    coverRetryAt = answer.cover ? Infinity : Date.now() + COVER_RETRY_MS;
    coverProblem = answer.problem ?? null;
    send(to, { type: 'cover', ...answer });
  } finally {
    reading = false;
  }
}

/** The badge and the hint on the extension's icon. */
function show(text, title) {
  chrome.action.setBadgeText({ text });
  chrome.action.setTitle({ title });
}

function send(to, message) {
  if (to.readyState === WebSocket.OPEN) to.send(JSON.stringify(message));
}

/** Makes the small picture the panel expects, or tells the problem. */
async function loadCover(url) {
  try {
    // The page shows the 64 px version, this is the 300 px one.
    const response = await fetch(url.replace('/ab67616d00004851', '/ab67616d00001e02'), { signal: AbortSignal.timeout(5000) });
    if (!response.ok) return { cover: null, problem: `HTTP ${response.status}` };
    const image = await createImageBitmap(await response.blob());
    const side = Math.min(image.width, image.height);
    const canvas = new OffscreenCanvas(COVER_SIDE, COVER_SIDE);
    const context = canvas.getContext('2d');
    context.imageSmoothingQuality = 'high';
    context.drawImage(image, (image.width - side) / 2, (image.height - side) / 2, side, side, 0, 0, COVER_SIDE, COVER_SIDE);
    const bytes = new Uint8Array(await (await canvas.convertToBlob({ type: 'image/jpeg', quality: 0.85 })).arrayBuffer());
    return { cover: `data:image/jpeg;base64,${btoa(String.fromCharCode(...bytes))}` };
  } catch (error) {
    return { cover: null, problem: error.name };
  }
}
