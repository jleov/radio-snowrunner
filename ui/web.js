// Se inyecta en la página de Vibras, en YouTube Music y en YouTube: pasa su audio por el efecto de cabina.
(() => {
  if (window.top !== window || !window.chrome || !chrome.webview) return;
  if (/(^|\.)google\.[a-z.]+$/.test(location.hostname)) return; // en la página para iniciar sesión no se toca nada
  const yt = location.hostname === 'music.youtube.com', yv = location.hostname === 'www.youtube.com', sitio = yt ? 'yt' : yv ? 'ytv' : '';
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
  let pedido = ''; // si mientras tanto pidieron otra cosa, la respuesta vieja no se manda
  const lista = (modo, items, error) => pedido === modo && chrome.webview.postMessage({ c: 'ytlista', modo, items, error: error || '' });
  // los temas de la lista; con la cuenta iniciada cada uno puede venir doble (canción y video) y se cuenta una sola vez
  const filas = () => {
    const s = new Set(), item = 'ytmusic-player-queue-item';
    for (const e of document.querySelectorAll(item)) s.add(e.closest('ytmusic-playlist-panel-video-wrapper-renderer') || e);
    return [...s].map(u => { const d = u.matches(item) ? [u] : [...u.querySelectorAll(item)], ya = d.find(e => e.hasAttribute('selected')); return { ya: !!ya, e: ya || d.find(e => !e.closest('#counterpart-renderer')) || d[0] }; });
  };
  const idAhora = () => { try { return rep().getVideoData().video_id || ''; } catch (e) { return ''; } };
  const clicFila = f => { const b = f && f.e.querySelector('ytmusic-play-button-renderer'); if (b) b.click(); return !!b; };
  // Anterior y Siguiente: primero el botón de YouTube Music; si el tema no cambió, por la lista; y si tampoco, abriendo el tema
  // el video para el celular: fotos chicas del reproductor, solo mientras alguien lo mira desde el Deck
  let clipHasta = 0, clipAnda = false, clipT = -1, clipUlt = 0, lienzo = null;
  const clipFoto = () => {
    clipAnda = Date.now() < clipHasta; if (!clipAnda) return;
    const t0 = performance.now(), v = document.querySelector('#movie_player video');
    try {
      if (v && v.videoWidth && v.readyState > 1 && (v.currentTime !== clipT || Date.now() - clipUlt > 1000)) {
        clipT = v.currentTime; clipUlt = Date.now(); const k = Math.min(640 / v.videoWidth, 480 / v.videoHeight, 1), w = Math.round(v.videoWidth * k), h = Math.round(v.videoHeight * k);
        if (!lienzo || lienzo.width !== w || lienzo.height !== h) { lienzo = document.createElement('canvas'); lienzo.width = w; lienzo.height = h; }
        lienzo.getContext('2d', { alpha: false, willReadFrequently: true }).drawImage(v, 0, 0, w, h);
        const s = lienzo.toDataURL('image/jpeg', .65); // convertToBlob espera a que la página esté libre y tarda cien veces más
        chrome.webview.postMessage('F' + s.slice(s.indexOf(',') + 1));
      }
    } catch (e) {}
    setTimeout(clipFoto, Math.max(5, 40 - (performance.now() - t0))); // hasta 25 por segundo
  };
  let vez = 0;
  const saltarTema = d => {
    const n = ++vez, antes = idAhora(), q = filas(), a = q.findIndex(f => f.ya), va = a < 0 ? null : q[a + d];
    const boton = document.querySelector('ytmusic-player-bar ' + (d > 0 ? '.next-button' : '.previous-button'));
    const avisar = x => chrome.webview.postMessage({ c: 'nota', x: 'YouTube Music, ' + (d > 0 ? 'siguiente' : 'anterior') + ': ' + x + ' (tema ' + (a + 1) + ' de ' + q.length + ', botón ' + !!boton + ', anuncio ' + anuncio() + ')' });
    quiere = true;
    if (d < 0 && !va) return irA(0);
    // pasado el comienzo, el botón Anterior solo reinicia el tema: por eso se va directo por la lista
    if (!(d < 0 && clicFila(va)) && boton) boton.click();
    const falta = () => n === vez && quiere && idAhora() === antes;
    setTimeout(() => {
      if (falta()) { avisar('no cambió, pruebo por la lista'); clicFila(va); }
      setTimeout(() => {
        const id = va && va.e.data && va.e.data.videoId;
        if (falta() && id) { avisar('no cambió, abro el tema'); poner(id); }
        else if (n === vez && quiere && !anuncio()) { const m = actual(); if (m && m.paused) { avisar('quedó parado, lo sigo'); m.play().catch(() => {}); } }
      }, 1800);
    }, 1500);
  };
  // «lado» es la lista que la radio muestra al costado: va aparte para no pisar lo que pidió el celular
  const mandarCola = (lado, items, error) => lado ? chrome.webview.postMessage({ c: 'ytlista', modo: 'lado', f: sitio, items, error: error || '' }) : lista('cola', items, error);
  const cola = lado => {
    const q = filas(), x = (e, s) => ((e.querySelector(s) || {}).textContent || '').trim();
    const a = Math.max(0, q.findIndex(f => f.ya));
    mandarCola(lado, q.map(({ e }, i) => ({ ...(lado ? { id: (e.data || {}).videoId || '' } : {}), i, titulo: x(e, '.song-title'), artista: x(e, '.byline'), ya: i === a })).slice(a, a + 40));
  };
  // ---- YouTube con video: solo se muestra el reproductor, con sus propios controles ----
  const pedir = async (que, mas) => (await fetch('/youtubei/v1/' + que + '?prettyPrint=false', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ context: ytcfg.get('INNERTUBE_CONTEXT'), ...mas }) })).json();
  const juntar = (o, clave, l = []) => { if (o && typeof o === 'object') { if (o[clave]) l.push(o[clave]); else for (const k in o) juntar(o[k], clave, l); } return l; };
  const buscarVideo = async q => {
    try {
      const l = juntar((await pedir('search', { query: q, params: 'EgIQAQ==' })).contents, 'videoRenderer').filter(v => v.videoId);
      lista('busca', l.slice(0, 30).map(v => ({ id: v.videoId, titulo: ((v.title || {}).runs || []).map(r => r.text).join(''), artista: [((v.ownerText || {}).runs || []).map(r => r.text).join(''), (v.lengthText || {}).simpleText].filter(Boolean).join(' • ') })), l.length ? '' : 'No encontré nada con ese nombre.');
    } catch (e) { lista('busca', [], 'No se pudo buscar. Probá de nuevo.'); }
  };
  // lee una página de YouTube con la sesión que haya: así entran también las listas privadas
  const pagina = async u => { const t = await (await fetch(u)).text(), i = t.indexOf('var ytInitialData = '); return i < 0 ? {} : JSON.parse(t.slice(i + 20, t.indexOf(';</scr' + 'ipt>', i))).contents; };
  const misVideos = async () => {
    if (!conSesion()) return lista('mias', [], 'Para ver tus videos iniciá sesión en la radio de la PC: Ajustes, Iniciar sesión.');
    const items = [{ id: 'LL', titulo: 'Videos que te gustaron', artista: 'Tus me gusta' }, { id: 'WL', titulo: 'Ver más tarde', artista: 'Lo que guardaste para después' }];
    try {
      for (const v of juntar(await pagina('/feed/playlists'), 'lockupViewModel')) {
        const m = (v.metadata || {}).lockupMetadataViewModel || {}, p = (juntar(m.metadata, 'metadataParts')[0] || []).map(x => (x.text || {}).content).filter(Boolean);
        if (v.contentType === 'LOCKUP_CONTENT_TYPE_PLAYLIST' && v.contentId && !items.some(x => x.id === v.contentId)) items.push({ id: v.contentId, titulo: (m.title || {}).content || '', artista: p.join(' • ') });
      }
    } catch (e) {}
    lista('mias', items);
  };
  const abrirVideos = async id => {
    if (!/^[\w-]{2,80}$/.test(id)) return;
    let v = ''; try { v = (juntar(await pagina('/playlist?list=' + id), 'watchEndpoint').find(x => x.playlistId === id && x.videoId) || {}).videoId || ''; } catch (e) {}
    if (v) location.href = '/watch?v=' + v + '&list=' + id; else chrome.webview.postMessage({ c: 'ytaviso', x: 'Esa lista está vacía' });
  };
  let deLista = new Set();
  // lo que la página de este video ya tiene cargado; si todavía es del anterior, no sirve
  const cargado = id => { const d = (document.querySelector('ytd-watch-flexy') || {}).data; return d && d.contents && ((d.currentVideoEndpoint || {}).watchEndpoint || {}).videoId === id ? d.contents : null; };
  const colaVideo = async lado => {
    const id = new URLSearchParams(location.search).get('v'); if (!id) return mandarCola(lado, []);
    const suya = new URLSearchParams(location.search).get('list');
    if (suya) try {
      const l = juntar(cargado(id) || await pagina(location.href), 'playlistPanelVideoRenderer').filter(v => v.videoId), tx = o => (o || {}).simpleText || ((o || {}).runs || []).map(r => r.text).join('');
      if (l.length) { deLista = new Set(l.map(v => v.videoId)); const a = Math.max(0, l.findIndex(v => v.videoId === id)); return mandarCola(lado, l.slice(a, a + 40).map(v => ({ id: v.videoId, titulo: tx(v.title), artista: tx(v.shortBylineText), ya: v.videoId === id }))); }
    } catch (e) {}
    try {
      const r = cargado(id) || (await pedir('next', { videoId: id })).contents, l = juntar(r, 'lockupViewModel').filter(v => v.contentType === 'LOCKUP_CONTENT_TYPE_VIDEO');
      // primero el que va a poner el botón Siguiente
      const b = document.querySelector('.ytp-next-button'), sigue = ((b && b.getAttribute('href') || '').match(/[?&]v=([\w-]{11})/) || [])[1], k = l.findIndex(v => v.contentId === sigue);
      if (k > 0) l.unshift(l.splice(k, 1)[0]); else if (k < 0 && sigue && sigue !== id) l.unshift({ contentId: sigue, metadata: { lockupMetadataViewModel: { title: { content: b.getAttribute('data-tooltip-text') || 'Video siguiente' } } } });
      mandarCola(lado, l.slice(0, 30).map(v => { const m = (v.metadata || {}).lockupMetadataViewModel || {}, p = juntar(m.metadata, 'metadataParts')[0] || []; return { id: v.contentId, titulo: (m.title || {}).content || '', artista: p[0] && p[0].text ? p[0].text.content : '' }; }));
    } catch (e) { mandarCola(lado, [], 'No se pudo cargar. Probá de nuevo.'); }
  };
  if (yv) {
    const estilo = document.createElement('style');
    estilo.textContent = `html.rsr,html.rsr body{overflow:hidden!important;background:#000!important}
html.rsr #masthead-container,html.rsr #secondary,html.rsr #below,html.rsr ytd-mini-guide-renderer,html.rsr #guide,html.rsr #chat,html.rsr #fixed-side-menu,html.rsr yt-side-rail-view-model,html.rsr .ytp-fullscreen-button,html.rsr .ytp-size-button,html.rsr .ytp-miniplayer-button{display:none!important}
html.rsr #movie_player{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;z-index:2000!important;border-radius:0!important}
html.rsr #movie_player video{width:100vw!important;height:100vh!important;left:0!important;top:0!important;object-fit:contain!important}
#rsrX{display:none;position:absolute;right:18px;top:18px;z-index:99;padding:12px 18px;border:0;border-radius:10px;background:#1b1003e0;color:#ffc062;font:700 16px "Segoe UI",sans-serif;cursor:pointer}
html.rsrmax #rsrX{display:block}html.rsrmax #movie_player.ytp-autohide #rsrX{opacity:0}`;
    const avisa = op => chrome.webview.postMessage({ c: 'video', op });
    const poner = () => {
      if (!document.documentElement) return;
      if (!estilo.isConnected && document.head) document.head.append(estilo);
      const si = location.pathname === '/watch', h = document.documentElement.classList;
      if (h.contains('rsr') !== si) { h.toggle('rsr', si); dispatchEvent(new Event('resize')); }
      const p = document.querySelector('#movie_player');
      if (p && !p.querySelector('#rsrX')) { const b = document.createElement('button'); b.id = 'rsrX'; b.textContent = 'Volver a la radio'; b.onclick = e => { e.stopPropagation(); avisa('salir'); }; p.append(b); }
    };
    setInterval(poner, 300);
    // al terminar sigue con el mismo que muestra la lista
    document.addEventListener('ended', () => { const id = idAhora(); setTimeout(() => { const p = rep(), b = document.querySelector('.ytp-next-button'); if (quiere && b && p && p.getPlayerState && p.getPlayerState() === 0 && idAhora() === id && !anuncio()) b.click(); }, 1200); }, true);
    addEventListener('keydown', e => { const op = e.key === 'Escape' ? 'salir' : e.key === 'f' && !e.ctrlKey ? 'max' : ''; if (op) { e.preventDefault(); e.stopImmediatePropagation(); avisa(op); } }, true);
    addEventListener('dblclick', e => { if (e.target.closest && e.target.closest('#movie_player')) { e.preventDefault(); e.stopImmediatePropagation(); avisa('max'); } }, true);
  }
  const buscar = async q => {
    if (yv) return buscarVideo(q);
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
    quiere = true; if (yv) { const l = new URLSearchParams(location.search).get('list'); location.href = '/watch?v=' + id + (l && deLista.has(id) ? '&list=' + l : ''); return; }
    const app = document.querySelector('ytmusic-app');
    if (app) app.dispatchEvent(new CustomEvent('yt-navigate', { bubbles: true, composed: true, detail: { endpoint: { watchEndpoint: { videoId: id } } } }));
    setTimeout(() => { if (!location.search.includes(id)) location.href = '/watch?v=' + id; }, app ? 2500 : 0);
  };
  chrome.webview.addEventListener('message', e => {
    const d = e.data, m = actual();
    if (d.t === 'sonido') { est = d; aplicar(); }
    if (/^yt(buscar|cola|mias)$/.test(d.t)) pedido = { ytbuscar: 'busca', ytcola: 'cola', ytmias: 'mias' }[d.t];
    if (sitio && d.t === 'ytbuscar') buscar(d.q);
    if (sitio && d.t === 'ytcola') yv ? colaVideo() : cola();
    if (sitio && d.t === 'ytlado') yv ? colaVideo(true) : cola(true);
    if (yv && d.t === 'max') document.documentElement.classList.toggle('rsrmax', d.v);
    if (yv && d.t === 'clip') { clipHasta = Date.now() + 3000; if (!clipAnda) clipFoto(); }
    if (sitio && d.t === 'pos') irA(+d.v);
    if (sitio && d.t === 'ytmias') yv ? misVideos() : mias();
    if (sitio && d.t === 'ytabrir') yv ? abrirVideos(d.q) : abrirLista(d.q);
    if (sitio && d.t === 'ytponer') poner(d.q);
    if (yt && d.t === 'ytsalto') { quiere = true; clicFila(filas()[+d.q]); }
    if (d.t === 'pausa') { quiere = false; for (const x of vistos) x.pause(); }
    if (d.t === 'sigue') { quiere = true; if (m) m.play().catch(() => {}); }
    if (yv && d.t === 'sig') { const b = document.querySelector('.ytp-next-button'); if (b) b.click(); }
    else if (yv && d.t === 'ant') { const p = rep(); if (p && p.getCurrentTime && p.getCurrentTime() > 5) irA(0); else if (history.length > 2) history.back(); }
    else if (yt && (d.t === 'sig' || d.t === 'ant')) saltarTema(d.t === 'sig' ? 1 : -1);
  });
  // tiempo del tema; en un anuncio no hay barra, porque no se puede adelantar
  const rep = () => document.querySelector('#movie_player');
  const anuncio = () => !!document.querySelector('.ad-showing, .ad-interrupting');
  let tiempo = '';
  const verTiempo = () => {
    const p = rep(), m = actual(); let pos = 0, dur = 0;
    try { if (p && p.getDuration) { pos = p.getCurrentTime(); dur = p.getDuration(); } else if (m) { pos = m.currentTime; dur = m.duration; } } catch (e) {}
    const aviso = anuncio(), vivo = !aviso && dur > 86400; // un video en vivo no tiene duración: sin barra
    if (aviso || vivo || !isFinite(dur) || !(dur > 0)) pos = dur = 0;
    const t = { c: 'tiempo', f: sitio, pos: Math.floor(pos), dur: Math.floor(dur), aviso }, j = JSON.stringify(t);
    if (j !== tiempo) { tiempo = j; chrome.webview.postMessage(t); }
  };
  const irA = s => {
    const p = rep(), m = actual(); if (!(s >= 0) || anuncio()) return;
    if (p && p.seekTo) p.seekTo(s, true); else if (m) m.currentTime = s;
    setTimeout(verTiempo, 150);
  };
  let sesion = null;
  setInterval(() => {
    if (sitio && window.ytcfg && ytcfg.get('INNERTUBE_CONTEXT') && conSesion() !== sesion) { sesion = conSesion(); chrome.webview.postMessage({ c: 'ytsesion', si: sesion }); }
    if (sitio) verTiempo();
    const m = actual(), md = navigator.mediaSession.metadata;
    const s = { suena: !!(m && !m.paused && !m.ended && (sitio || (m.currentTime > 0 && m.readyState > 2))), titulo: sitio && md && (yt || location.pathname === '/watch') ? md.title : '', artista: sitio && md ? md.artist : '',
      tapa: sitio && md && md.artwork && md.artwork.length ? md.artwork[md.artwork.length - 1].src : '' };
    if (sitio) s.id = s.titulo ? idAhora() : '';
    const j = JSON.stringify(s);
    if (j !== ultimo) { ultimo = j; chrome.webview.postMessage({ c: 'web', f: sitio, ...s }); }
  }, 700);
  chrome.webview.postMessage({ c: 'weblista' });
  if (!sitio) { // la radio en vivo arranca sola
    let n = 0;
    const t = setInterval(() => {
      const m = actual();
      if (!quiere || (m && !m.paused && m.currentTime > 0) || ++n > 15) return clearInterval(t);
      if (m) m.play().catch(() => {});
    }, 1000);
  }
})();
