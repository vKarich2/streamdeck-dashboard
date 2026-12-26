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
let looking = null;
/** What the popup shows. Link: null before the first try, then "on", "off" or "busy". */
const state = { tabs: 0, link: null, track: null, trackProblem: '', cover: null, coverProblem: null };

// Chrome stops this worker when it is idle. Messages from the PC app every second keep it running,
// and the alarm wakes it up to look for the app and for a Spotify tab.
chrome.runtime.onInstalled.addListener(connect);
chrome.runtime.onStartup.addListener(connect);
chrome.alarms.create('connect', { periodInMinutes: 0.5 });
chrome.alarms.onAlarm.addListener(connect);
chrome.runtime.onMessage.addListener((message, _sender, answer) => {
  if (message.type === 'press') pressInTab(message.command).then(() => answer(null));
  else connect().then(look).then(() => answer(state));
  return true; // The answer comes later.
});
connect();

async function connect() {
  if (socket) return;
  const tabs = await chrome.tabs.query({ url: SPOTIFY });
  if (socket || tabs.length === 0) return;
  const opened = (socket = new WebSocket(ADDRESS));
  let sentCover;
  opened.onopen = () => {
    state.link = 'on';
    showBadge();
  };
  opened.onclose = ({ code }) => {
    if (socket === opened) socket = null;
    state.link = state.tabs === 0 ? null : code === 4409 ? 'busy' : 'off'; // Without a tab the worker hangs up itself.
    showBadge();
  };
  opened.onmessage = async ({ data }) => {
    const message = JSON.parse(data);
    if (message.type === 'command') pressInTab(message.command);
    if (message.type !== 'read') return;
    await look();
    if (state.tabs === 0) return opened.close();
    const { track, trackProblem, cover, coverProblem } = state;
    send({ type: 'track', track, problem: track ? null : trackProblem });
    const answer = JSON.stringify({ type: 'cover', cover, problem: coverProblem });
    if (answer !== sentCover) send(JSON.parse((sentCover = answer)));
  };
  function send(message) {
    if (opened.readyState === WebSocket.OPEN) opened.send(JSON.stringify(message));
  }
}

async function inTab(id, func, ...args) {
  try {
    const [answer] = await chrome.scripting.executeScript({ target: { tabId: id }, func, args });
    return answer?.result ?? null;
  } catch {
    return null; // The tab is closed, still loading or asleep.
  }
}

async function pressInTab(command) {
  if (tabId !== null) await inTab(tabId, press, command);
}

/** Reads the tabs into the state. The PC app and the popup may ask at the same time: one look is enough for both. */
function look() {
  looking ??= readTabs().finally(() => (looking = null));
  return looking;
}

async function readTabs() {
  const tabs = await chrome.tabs.query({ url: SPOTIFY });
  let player = null;
  let problem = 'page not readable';
  for (const { id } of tabs) {
    player = await inTab(id, readPlayer);
    if (player?.track) {
      if (tabId !== id) chrome.tabs.update(id, { autoDiscardable: false }); // Or Chrome unloads it to save memory.
      tabId = id;
      break;
    }
    problem = player?.problem ?? problem;
    player = null;
  }
  Object.assign(state, { tabs: tabs.length, track: player?.track ?? null, trackProblem: problem });
  updateCover(player?.cover ?? null);
  showBadge();
}

/** Does not wait for the picture: the track must not be late because of it. */
async function updateCover(url) {
  if (url === coverUrl && Date.now() < coverRetryAt) return;
  if (url !== coverUrl) Object.assign(state, { cover: null, coverProblem: url || !state.track ? null : 'no image on the page' });
  coverUrl = url;
  coverRetryAt = Infinity;
  if (!url) return;
  const answer = await loadCover(url);
  if (url !== coverUrl) return; // The track has changed meanwhile.
  Object.assign(state, { cover: answer.cover, coverProblem: answer.problem ?? null });
  if (!answer.cover) coverRetryAt = Date.now() + COVER_RETRY_MS;
}

function showBadge() {
  const text = state.link === 'off' || state.link === 'busy' ? 'off' : state.tabs > 0 && !state.track ? '?' : state.coverProblem ? 'img' : '';
  chrome.action.setBadgeText({ text });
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
