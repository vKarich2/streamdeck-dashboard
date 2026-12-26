// Runs inside the Spotify tab. Each function is sent there alone, so it must not use anything outside itself.
// Spotify does not promise these data-testid names. If the track stops showing, check them first.

/** Without a track, `problem` tells which parts of the page were found. It must not hold any names. */
export function readPlayer() {
  const byId = (id, root = document) => root.querySelector(`[data-testid="${id}"]`);
  const text = (element) => element?.textContent.trim() ?? '';
  const seconds = (time) =>
    /^-?\d+(:\d\d)+$/.test(time) ? time.replace('-', '').split(':').reduce((all, part) => all * 60 + Number(part), 0) : null;

  // "Track • Artist" while playing. The only source if the names below change.
  const tab = document.title.split(' • ');
  const widget = byId('now-playing-widget');
  const links = widget ? [...widget.querySelectorAll('a[href*="/artist/"], a[href*="/show/"]')].map(text) : [];
  const title = (widget && text(byId('context-item-info-title', widget) ?? byId('context-item-link', widget) ?? widget.querySelector('a[href*="/track/"], a[href*="/episode/"]'))) || (tab.length > 1 ? tab[0] : '');
  if (!title) {
    const found = (element) => (element ? 'yes' : 'no');
    return { track: null, cover: null, problem: `bar ${found(widget)}, button ${found(byId('control-button-playpause'))}, login ${found(byId('login-button'))}` };
  }
  const artist = [...new Set(links.filter(Boolean))].join(', ') || text(widget && byId('context-item-info-subtitles', widget)) || (tab.length > 1 ? tab[1] : '');

  // The label is what a press will do, in the language of the page: English, German, Russian, Ukrainian.
  const label = byId('control-button-playpause')?.getAttribute('aria-label') ?? '';
  const playing = /paus|пауз|приостан|призупин/i.test(label)
    || (!/play|abspiel|wiedergeb|воспроизв|слушать|играть|відтвор|грати/i.test(label) && tab.length > 1);

  const positionSec = seconds(text(byId('playback-position')));
  const end = text(byId('playback-duration'));
  // A click there switches it to the time left, shown with a minus.
  const durationSec = end.startsWith('-') && positionSec !== null ? positionSec + seconds(end) : seconds(end);
  return {
    track: { title: title.slice(0, 300), artist: artist.slice(0, 300), playing, positionSec, durationSec },
    // With the enlarged cover open, the picture moves out of the widget.
    cover: (widget?.querySelector('img') ?? document.querySelector('[data-testid="cover-art-image"], [data-testid="cover-art-image"] img'))?.src || null
  };
}

export function press(command) {
  const ids = { playPause: 'control-button-playpause', next: 'control-button-skip-forward', previous: 'control-button-skip-back' };
  document.querySelector(`[data-testid="${ids[command]}"]`)?.click();
}
