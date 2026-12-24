import { press, readPlayer } from './page.js';

// The port from settings.json of the PC app. Protocol: docs/PROTOCOL.md.
const ADDRESS = 'ws://127.0.0.1:8787/browser';
const SPOTIFY = 'https://open.spotify.com/*';
const COVER_SIDE = 168;

let socket = null;
let tabId = null;
let coverUrl = null;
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
  opened.onopen = () => chrome.action.setBadgeText({ text: '' });
  opened.onclose = () => {
    if (socket === opened) socket = null;
    chrome.action.setBadgeText({ text: 'off' });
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
    for (const { id } of tabs) {
      player = await inTab(id, readPlayer);
      if (!player) continue;
      if (tabId !== id) chrome.tabs.update(id, { autoDiscardable: false }); // Or Chrome unloads it to save memory.
      tabId = id;
      break;
    }
    send(to, { type: 'track', track: player?.track ?? null });
    chrome.action.setBadgeText({ text: player ? '' : '?' });
    const url = player?.cover ?? null;
    if (url === coverUrl) return;
    coverUrl = url;
    send(to, { type: 'cover', cover: null });
    const cover = url && (await loadCover(url));
    if (cover) send(to, { type: 'cover', cover });
  } finally {
    reading = false;
  }
}

function send(to, message) {
  if (to.readyState === WebSocket.OPEN) to.send(JSON.stringify(message));
}

/** Makes the small picture the panel expects. Returns null if there is none. */
async function loadCover(url) {
  try {
    // The page shows the 64 px version, this is the 300 px one.
    const response = await fetch(url.replace('/ab67616d00004851', '/ab67616d00001e02'), { signal: AbortSignal.timeout(5000) });
    if (!response.ok) return null;
    const image = await createImageBitmap(await response.blob());
    const side = Math.min(image.width, image.height);
    const canvas = new OffscreenCanvas(COVER_SIDE, COVER_SIDE);
    const context = canvas.getContext('2d');
    context.imageSmoothingQuality = 'high';
    context.drawImage(image, (image.width - side) / 2, (image.height - side) / 2, side, side, 0, 0, COVER_SIDE, COVER_SIDE);
    const bytes = new Uint8Array(await (await canvas.convertToBlob({ type: 'image/jpeg', quality: 0.85 })).arrayBuffer());
    return `data:image/jpeg;base64,${btoa(String.fromCharCode(...bytes))}`;
  } catch {
    return null;
  }
}
