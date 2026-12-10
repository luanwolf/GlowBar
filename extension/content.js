// Lê a fila da página (YouTube Music ou SoundCloud) e obedece ao GlowBar: tocar um item, aleatório, repetir.
// Os seletores seguem o site de hoje: se o site mudar o layout, é aqui que se ajusta.
(() => {
// já tem um script vivo nesta aba (o manifesto e a reinjeção podem chegar os dois)? Um órfão de antes de recarregar não conta
if (window.__glowbarAlive?.()) return;
window.__glowbarAlive = () => { try { return !!chrome.runtime?.id; } catch { return false; } };
const VERSION = chrome.runtime.getManifest().version;
const site = location.hostname.includes('soundcloud') ? 'soundcloud' : 'ytmusic';
const text = (el) => (el ? el.textContent.trim() : '');
const wait = (ms) => new Promise((r) => setTimeout(r, ms));

const sites = {
  ytmusic: {
    items: () => document.querySelectorAll('ytmusic-player-queue ytmusic-player-queue-item'),
    read(items) {
      const bar = document.querySelector('ytmusic-player-bar');
      const video = document.querySelector('video');
      return {
        name: text(document.querySelector('ytmusic-queue-header-renderer .subtitle')),
        items: [...items].map((i) => ({ title: text(i.querySelector('.song-title')), artist: text(i.querySelector('.byline')), current: i.hasAttribute('selected') })),
        now: text(document.querySelector('ytmusic-player-bar .title')),
        playing: !!video && !video.paused,
        // aqui o aleatório embaralha a fila uma vez, não fica ligado
        shuffle: null,
        repeat: { NONE: 0, ONE: 1, ALL: 2 }[bar?.getAttribute('repeat-mode')] ?? 0,
      };
    },
    play(item) { (item.querySelector('ytmusic-play-button-renderer') || item).click(); },
    shuffle() { document.querySelector('ytmusic-player-bar .shuffle')?.click(); },
    repeat() { document.querySelector('ytmusic-player-bar .repeat')?.click(); }, // nenhum → todas → uma
  },
  soundcloud: {
    items: () => document.querySelectorAll('.queue .queueItemView'),
    read(items) {
      const rep = document.querySelector('.repeatControl')?.classList;
      return {
        name: 'Próximas',
        items: [...items].map((i) => ({ title: text(i.querySelector('.queueItemView__title')), artist: text(i.querySelector('.queueItemView__username')), current: i.classList.contains('m-active') })),
        now: document.querySelector('.playbackSoundBadge__titleLink')?.getAttribute('title') || '',
        playing: !!document.querySelector('.playControls__play.playing'),
        shuffle: !!document.querySelector('.shuffleControl.m-shuffling'),
        repeat: rep?.contains('m-one') ? 1 : rep?.contains('m-all') ? 2 : 0,
      };
    },
    play(item) { (item.querySelector('.queueItemView__playButton, .sc-button-play') || item).click(); },
    shuffle() { document.querySelector('.shuffleControl')?.click(); },
    repeat() { document.querySelector('.repeatControl')?.click(); }, // nenhum → uma → todas
    // a lista do SoundCloud só existe com o painel "Próximas" aberto: abre, lê e fecha
    async open() {
      const show = document.querySelector('.playbackSoundBadge__showQueue');
      if (!show || this.items().length) return false;
      show.click();
      await wait(600);
      return true;
    },
    close() { document.querySelector('.queue__hide')?.click(); },
  },
}[site];

let last = '';
let kept = [];   // SoundCloud: a fila lida da última vez que o painel abriu
function report(force) {
  const items = sites.items();
  const m = Object.assign({ type: 'queue', service: site, v: VERSION }, sites.read(items));
  if (!items.length && kept.length) m.items = kept; // painel fechado: manda a última lista lida
  else if (items.length) kept = m.items;
  if (!m.now && !m.items.length) return; // nada tocando nesta aba
  const json = JSON.stringify(m);
  if (!force && json === last) return;
  last = json;
  try { chrome.runtime.sendMessage(m).catch(() => {}); } catch { /* extensão recarregada: esta página fica sem ponte até recarregar */ }
}

setInterval(() => report(false), 1500); // manda quando a fila, a música ou os botões mudam
setInterval(() => report(true), 20000); // e a cada 20 s, para a ponte não dormir

chrome.runtime.onMessage.addListener(async (m) => {
  const opened = (m.type === 'get' || m.type === 'play') && sites.open ? await sites.open() : false;
  if (m.type === 'get') report(true);
  if (m.type === 'play') { const item = sites.items()[m.index]; if (item) sites.play(item); }
  if (m.type === 'shuffle') sites.shuffle();
  if (m.type === 'repeat') sites.repeat();
  await wait(m.type === 'play' ? 800 : 300);
  report(true);
  if (opened) sites.close();
});
})();
