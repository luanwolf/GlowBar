// Ponte entre as abas de música e o GlowBar (WebSocket em 127.0.0.1, só no seu PC).
const ADDRESS = 'ws://127.0.0.1:38520/';
const VERSION = chrome.runtime.getManifest().version;
const SITES = ['https://music.youtube.com/*', 'https://soundcloud.com/*'];
let ws = null;
let active = null;       // aba cuja fila vai para o GlowBar
const lists = {};        // última fila de cada aba

function connect() {
  if (ws && ws.readyState <= 1) return;
  try { ws = new WebSocket(ADDRESS); } catch { ws = null; return; }
  ws.onopen = () => {
    ws.send(JSON.stringify({ type: 'hello', v: VERSION }));
    if (active != null && lists[active]) send(lists[active]);
  };
  ws.onclose = () => { ws = null; };
  ws.onerror = () => {};
  ws.onmessage = (e) => {
    let m;
    try { m = JSON.parse(e.data); } catch { return; }
    // o GlowBar atualizou a pasta da extensão: recarrega para pegar os arquivos novos
    if (m.type === 'reload') { chrome.runtime.reload(); return; }
    if (['play', 'get', 'shuffle', 'repeat'].includes(m.type) && active != null)
      chrome.tabs.sendMessage(active, m).catch(() => {});
  };
}

function send(m) {
  if (ws && ws.readyState === 1) ws.send(JSON.stringify(m));
  else connect(); // GlowBar fechado ou ainda conectando: a fila vai no onopen
}

chrome.runtime.onMessage.addListener((m, sender) => {
  if (m.type !== 'queue' || !sender.tab) return;
  const id = sender.tab.id;
  lists[id] = m;
  // a aba que está tocando manda; com nada tocando, fica a última que tocou
  if (m.playing || active == null || active === id || !lists[active]) {
    active = id;
    send(m);
  }
});

chrome.tabs.onRemoved.addListener((id) => {
  delete lists[id];
  if (active === id) { active = null; send({ type: 'queue', items: [], v: VERSION }); }
});

// instalada ou recarregada: as abas já abertas ganham o script novo sem precisar recarregar a página
chrome.runtime.onInstalled.addListener(async () => {
  for (const tab of await chrome.tabs.query({ url: SITES }))
    chrome.scripting.executeScript({ target: { tabId: tab.id }, files: ['content.js'] }).catch(() => {});
});

connect();
