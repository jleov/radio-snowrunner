// Se inyecta en la página de Vibras y en YouTube Music: pasa su audio por el efecto de cabina.
(() => {
  if (window.top !== window || !window.chrome || !chrome.webview) return;
  if (/(^|\.)google\.[a-z.]+$/.test(location.hostname)) return; // en la página para iniciar sesión no se toca nada
  const yt = location.hostname === 'music.youtube.com';
  let cab, est = { vol: .5, dentro: true, fuera: .3 }, ultimo = '', quiere = true;
  const vistos = new Set(), enlazados = new WeakSet();
  const aplicar = () => {
    if (cab) cab.poner(est.vol, est.dentro, est.fuera);
    for (const m of vistos) if (!enlazados.has(m)) m.volume = est.vol * est.vol * (est.dentro === false ? est.fuera : .85);
  };
  const enlazar = m => {
    vistos.add(m);
    if (!enlazados.has(m) && (m.currentSrc || m.src || '').startsWith('blob:')) {
      try { cab = cab || Cabina(); cab.ctx.createMediaElementSource(m).connect(cab.entrada); enlazados.add(m); m.volume = 1; } catch (e) {}
    }
    aplicar();
  };
  const jugar = HTMLMediaElement.prototype.play;
  HTMLMediaElement.prototype.play = function () { enlazar(this); return jugar.apply(this, arguments); };
  document.addEventListener('playing', e => { if (e.target instanceof HTMLMediaElement) enlazar(e.target); }, true);
  const actual = () => [...vistos].find(m => !m.paused) || [...vistos].pop() || document.querySelector('video,audio');
  // ---- YouTube Music: buscar y elegir sin abrir su ventana ----
  const lista = (modo, items, error) => chrome.webview.postMessage({ c: 'ytlista', modo, items, error: error || '' });
  const cola = () => {
    const q = [...document.querySelectorAll('ytmusic-player-queue-item')], x = (e, s) => ((e.querySelector(s) || {}).textContent || '').trim();
    const a = Math.max(0, q.findIndex(e => e.hasAttribute('selected')));
    lista('cola', q.map((e, i) => ({ i, titulo: x(e, '.song-title'), artista: x(e, '.byline'), ya: i === a })).slice(a, a + 40));
  };
  const buscar = async q => {
    try {
      // el filtro pide solo canciones; si no hay ninguna, se busca en todo
      for (const params of ['EgWKAQIIAWoKEAkQBRAKEAMQBA==', undefined]) {
        const r = await fetch('/youtubei/v1/search?prettyPrint=false', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ context: ytcfg.get('INNERTUBE_CONTEXT'), query: q, params }) });
        const l = [], ver = o => { if (!o || typeof o !== 'object') return; const m = o.musicResponsiveListItemRenderer; if (m) { if (m.playlistItemData && m.playlistItemData.videoId) l.push(m); return; } for (const k in o) ver(o[k]); };
        ver((await r.json()).contents);
        const col = (m, i) => (((m.flexColumns[i] || {}).musicResponsiveListItemFlexColumnRenderer || {}).text || {}).runs || [];
        if (l.length || !params) return lista('busca', l.slice(0, 30).map(m => ({ id: m.playlistItemData.videoId, titulo: col(m, 0).map(r => r.text).join(''), artista: col(m, 1).map(r => r.text).join('') })), l.length ? '' : 'No encontré nada con ese nombre.');
      }
    } catch (e) { lista('busca', [], 'No se pudo buscar. Probá de nuevo.'); }
  };
  // ---- las listas de quien inició sesión ----
  const navegar = endpoint => { const app = document.querySelector('ytmusic-app'); if (app) app.dispatchEvent(new CustomEvent('yt-navigate', { bubbles: true, composed: true, detail: { endpoint } })); return !!app; };
  const conSesion = () => !!(window.ytcfg && ytcfg.get('LOGGED_IN'));
  const mias = async () => {
    if (!conSesion()) return lista('mias', [], 'Para ver tus músicas iniciá sesión en la radio de la PC: Ajustes, Iniciar sesión.');
    const todas = () => [...document.querySelectorAll('ytmusic-two-row-item-renderer')].map(e => e.data).filter(Boolean);
    const antes = new Set(location.pathname === '/library/playlists' ? [] : todas());
    if (!antes.size && location.pathname === '/library/playlists'); else navegar({ browseEndpoint: { browseId: 'FEmusic_liked_playlists' } });
    const idDe = o => { if (!o || typeof o !== 'object') return ''; const p = o.watchPlaylistEndpoint || o.watchEndpoint; if (p && p.playlistId) return p.playlistId; for (const k in o) { const r = idDe(o[k]); if (r) return r; } return ''; };
    const texto = x => ((x || {}).runs || []).map(r => r.text).join('');
    let n = -1, igual = 0, l = [];
    for (let i = 0; i < 16; i++) {
      await new Promise(r => setTimeout(r, 500));
      if (n > 0) scrollTo(0, document.documentElement.scrollHeight); // con muchas listas, el resto carga al bajar
      l = todas().filter(d => !antes.has(d)); igual = l.length && l.length === n ? igual + 1 : 0; n = l.length; if (igual === 3) break;
    }
    const items = [{ id: 'LM', titulo: 'Música que te gustó', artista: 'Tus me gusta' }];
    for (const d of l) {
      const b = ((d.navigationEndpoint || {}).browseEndpoint || {}).browseId || '', id = b.startsWith('VL') ? b.slice(2) : idDe(d.thumbnailOverlay) || idDe(d.menu);
      if (id && !items.some(x => x.id === id)) items.push({ id, titulo: texto(d.title), artista: texto(d.subtitle) });
    }
    lista('mias', items);
  };
  const abrirLista = id => {
    if (!/^[\w-]{2,80}$/.test(id)) return;
    quiere = true; const va = navegar({ watchPlaylistEndpoint: { playlistId: id } });
    setTimeout(() => { if (!location.search.includes(id)) location.href = '/watch?list=' + id; }, va ? 3500 : 0);
  };
  const poner = id => {
    if (!/^[\w-]{11}$/.test(id)) return;
    quiere = true; const app = document.querySelector('ytmusic-app');
    if (app) app.dispatchEvent(new CustomEvent('yt-navigate', { bubbles: true, composed: true, detail: { endpoint: { watchEndpoint: { videoId: id } } } }));
    setTimeout(() => { if (!location.search.includes(id)) location.href = '/watch?v=' + id; }, app ? 2500 : 0);
  };
  chrome.webview.addEventListener('message', e => {
    const d = e.data, m = actual();
    if (d.t === 'sonido') { est = d; aplicar(); }
    if (yt && d.t === 'ytbuscar') buscar(d.q);
    if (yt && d.t === 'ytcola') cola();
    if (yt && d.t === 'pos') irA(+d.v);
    if (yt && d.t === 'ytmias') mias();
    if (yt && d.t === 'ytabrir') abrirLista(d.q);
    if (yt && d.t === 'ytponer') poner(d.q);
    if (yt && d.t === 'ytsalto') { const q = document.querySelectorAll('ytmusic-player-queue-item')[+d.q], b = q && q.querySelector('ytmusic-play-button-renderer'); if (b) b.click(); }
    if (d.t === 'pausa') { quiere = false; for (const x of vistos) x.pause(); }
    if (d.t === 'sigue') { quiere = true; if (m) m.play().catch(() => {}); }
    if (d.t === 'sig' || d.t === 'ant') {
      const b = document.querySelector('ytmusic-player-bar ' + (d.t === 'sig' ? '.next-button' : '.previous-button'));
      if (b) b.click();
    }
  });
  // tiempo del tema; en un anuncio no hay barra, porque no se puede adelantar
  const rep = () => document.querySelector('#movie_player');
  const anuncio = () => !!document.querySelector('.ad-showing, .ad-interrupting');
  let tiempo = '';
  const verTiempo = () => {
    const p = rep(), m = actual(); let pos = 0, dur = 0;
    try { if (p && p.getDuration) { pos = p.getCurrentTime(); dur = p.getDuration(); } else if (m) { pos = m.currentTime; dur = m.duration; } } catch (e) {}
    if (anuncio() || !isFinite(dur) || !(dur > 0)) pos = dur = 0;
    const t = { c: 'tiempo', pos: Math.floor(pos), dur: Math.floor(dur) }, j = JSON.stringify(t);
    if (j !== tiempo) { tiempo = j; chrome.webview.postMessage(t); }
  };
  const irA = s => {
    const p = rep(), m = actual(); if (!(s >= 0) || anuncio()) return;
    if (p && p.seekTo) p.seekTo(s, true); else if (m) m.currentTime = s;
    setTimeout(verTiempo, 150);
  };
  let sesion = null;
  setInterval(() => {
    if (yt && window.ytcfg && ytcfg.get('INNERTUBE_CONTEXT') && conSesion() !== sesion) { sesion = conSesion(); chrome.webview.postMessage({ c: 'ytsesion', si: sesion }); }
    if (yt) verTiempo();
    const m = actual(), md = navigator.mediaSession.metadata;
    const s = { suena: !!(m && !m.paused && !m.ended && (yt || (m.currentTime > 0 && m.readyState > 2))), titulo: yt && md ? md.title : '', artista: yt && md ? md.artist : '',
      tapa: yt && md && md.artwork && md.artwork.length ? md.artwork[md.artwork.length - 1].src : '' };
    const j = JSON.stringify(s);
    if (j !== ultimo) { ultimo = j; chrome.webview.postMessage({ c: 'web', yt, ...s }); }
  }, 700);
  chrome.webview.postMessage({ c: 'weblista' });
  if (!yt) { // la radio en vivo arranca sola
    let n = 0;
    const t = setInterval(() => {
      const m = actual();
      if (!quiere || (m && !m.paused && m.currentTime > 0) || ++n > 15) return clearInterval(t);
      if (m) m.play().catch(() => {});
    }, 1000);
  }
})();
