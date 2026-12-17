'use strict';
const $ = selector => document.querySelector(selector);
const all = selector => document.querySelectorAll(selector);
const root = document.documentElement;
const bridge = window.chrome.webview;
const send = (action, data = {}) => bridge.postMessage({ action, ...data });
const icon = name => `<svg aria-hidden="true"><use href="#${name}"/></svg>`;
const providers = { google:'Google', duck:'DuckDuckGo' };
const palettes = [
  ['#51b5ff','#5055fa','Океан'], ['#b589ff','#713ae6','Ирис'],
  ['#ff89c5','#da3470','Пион'], ['#ffb051','#ef4d30','Закат'],
  ['#46e1bd','#008d95','Мята'], ['#d3d9e3','#6a7892','Серебро']
];
const defaults = {
  ...extraDefaults,
  theme:'dark', engine:'google', color1:palettes[5][0], color2:palettes[5][1], design:3,
  glass:true, motion:true, gradient:true
};
const initialLinks = [
  ['YouTube','https://www.youtube.com/','youtube'],
  ['Telegram','https://web.telegram.org/','telegram'],
  ['GitHub','https://github.com/','github'],
  ['Gmail','https://mail.google.com/','gmail'],
  ['Wikipedia','https://www.wikipedia.org/','wiki'],
  ['Cinailo','https://cinailo.com/']
];
function read(key, fallback) {
  try { return JSON.parse(localStorage.getItem(key)) ?? fallback; }
  catch { return fallback; }
}
const savedPrefs = read('settings', {});
const prefs = { ...defaults, ...savedPrefs };
if (!savedPrefs.design) {
  // Migrate the former defaults once, keeping custom swatches and saved links.
  if (prefs.color1 === palettes[0][0] && prefs.color2 === palettes[0][1] && prefs.gradient) {
    prefs.color1 = defaults.color1;
    prefs.color2 = defaults.color2;
  }
  prefs.clock = false;
  prefs.design = defaults.design;
}
if (!Object.hasOwn(wallpapers,prefs.wallpaper) && !isPersonalWallpaper(prefs.wallpaper)) prefs.wallpaper = defaults.wallpaper;
if (!Object.hasOwn(savedPrefs,'blockMicrophone') && savedPrefs.blockMedia) prefs.blockMicrophone = true;
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const gameEffectsOff = () => prefs.game && prefs.gameEffects;
const motionEnabled = () => prefs.motion && !gameEffectsOff() && !reduced.matches;
let pointerTarget;
function followMouse(event, closedId = null, targetId = null) {
  pointerTarget = event.isTrusted && event.detail > 0 && event.pointerType === 'mouse'
    ? {closedId, targetId, time:performance.now()} : null;
}
let clockTimer;
let lastLayout = '';
function loadLinks() {
  const saved = read('links', null);
  // Mark the migration even on a fresh profile so deleting the shortcut sticks.
  if (!localStorage.getItem('cinailoShortcutV1')) {
    if (Array.isArray(saved) && !saved.some(([,url]) => /^https?:\/\/(?:www\.)?cinailo\.com\/?$/i.test(url))) {
      saved.splice(5, 0, initialLinks[5]);
      localStorage.setItem('links', JSON.stringify(saved));
    }
    localStorage.setItem('cinailoShortcutV1', '1');
  }
  return Array.isArray(saved) ? saved : initialLinks.slice();
}
const links = loadLinks();
let state = {};
let editing = -1;
const drafts = new Map();

function button(title, html, click) {
  const b = document.createElement('button');
  b.type = 'button';
  b.setAttribute('aria-label', title);
  b.innerHTML = html;
  b.onclick = click;
  return b;
}

const hint = $('#hint');
let hintTarget = null;
function showHint(target) {
  if (target === hintTarget) return;
  hintTarget = target;
  const text = target?.dataset.hint || target?.getAttribute('aria-label') || '';
  // Website tabs cover the shell below the toolbar with a native WebView.
  if (state.mode === 'web') {
    send('hint', {url:text, id:state.active});
    return;
  }
  if (text) hint.firstChild.textContent = text;
  hint.classList.toggle('visible', !!text);
}
function clearHint() { showHint(null); }
const hintSelector = '[data-hint],button[aria-label]:enabled';
document.addEventListener('pointerover', e => {
  if (e.pointerType === 'touch' || e.target.closest('dialog')) return;
  showHint(e.target.closest(hintSelector));
});
document.addEventListener('pointerout', e => {
  if (!hintTarget?.contains(e.relatedTarget)) clearHint();
});
document.addEventListener('pointerdown', clearHint);
document.addEventListener('scroll', clearHint, true);
window.addEventListener('blur', clearHint);
window.addEventListener('resize', clearHint);

function layout() {
  const dropdown = $('#addressMatches');
  let bottom = $('header').getBoundingClientRect().bottom;
  root.style.setProperty('--header-bottom',Math.round(bottom)+'px');
  if (!dropdown.hidden) {
    const address = $('#addressForm').getBoundingClientRect();
    dropdown.style.left = address.left+'px';
    dropdown.style.width = address.width+'px';
    if (state.mode === 'web') bottom = Math.max(bottom, dropdown.getBoundingClientRect().bottom + 4);
  }
  const height = Math.round(bottom * devicePixelRatio);
  const key = [height,prefs.theme,motionEnabled()].join();
  if (key === lastLayout) return;
  lastLayout = key;
  send('layout', {height, light:prefs.theme === 'light', motion:motionEnabled()});
}
function apply(patch = {}) {
  if (['engine','suggest','onlineSuggest'].some(key => key in patch && patch[key] !== prefs[key])) hideSuggestions();
  Object.assign(prefs, patch);
  localStorage.setItem('settings', JSON.stringify(prefs));
  root.classList.toggle('light', prefs.theme === 'light');
  root.classList.toggle('flat', !prefs.glass || gameEffectsOff());
  root.classList.toggle('still', !prefs.motion || gameEffectsOff());
  const a = prefs.color1, b = prefs.gradient ? prefs.color2 : a;
  root.style.setProperty('--a', a);
  root.style.setProperty('--b', b);
  const brightness = hex => [1,3,5].reduce((v,i,j) => v + parseInt(hex.slice(i,i+2),16) * [.299,.587,.114][j],0);
  root.style.setProperty('--contrast', brightness(a)+brightness(b) > 320 ? '#101627' : 'white');
  for (const id of ['motion','glass','gradient']) $('#'+id).checked = prefs[id];
  for (const id of ['color1','color2']) $('#'+id).value = prefs[id];
  $('#color2').hidden = !prefs.gradient;
  all('[data-theme]').forEach(el => el.classList.toggle('selected', el.dataset.theme === prefs.theme));
  all('#swatches button').forEach((el,i) => {
    const [x,y] = palettes[i];
    el.style.background = prefs.gradient ? `linear-gradient(125deg,${x},${y})` : x;
    el.classList.toggle('selected', x === a && (!prefs.gradient || y === b));
  });
  const provider = providers[prefs.engine];
  $('#engine').innerHTML = icon(prefs.engine) + icon('down');
  $('#engine').setAttribute('aria-label','Поисковая система · ' + provider);
  $('#query').placeholder = 'Поиск в ' + provider + ' или адрес сайта';
  all('[data-provider]').forEach(el => {
    const active = el.dataset.provider === prefs.engine;
    el.classList.toggle('selected', active);
    el.setAttribute('aria-pressed', active);
    el.innerHTML = icon(el.dataset.provider) + providers[el.dataset.provider] +
      (active && el.parentNode.id === 'engines' ? icon('check') : '');
  });
  applyExtra();
  layout();
}
function menu(open) {
  $('#engines').hidden = !open;
  $('#engine').setAttribute('aria-expanded', open);
}
for (const [key,label] of Object.entries(providers)) {
  for (const area of ['engines','choices']) {
    const b = button(label, '', () => {
      apply({engine:key});
      menu(false);
      if (area === 'engines') $('#query').focus();
    });
    b.dataset.provider = key;
    $('#'+area).append(b);
  }
}
for (const [color1,color2,label] of palettes)
  $('#swatches').append(button(label,'', () => apply({color1,color2})));
for (const id of ['motion','glass','gradient','color1','color2'])
  $('#'+id).oninput = e => apply({[id]:e.target.type === 'color' ? e.target.value : e.target.checked});
all('[data-theme]').forEach(el => el.onclick = () => apply({theme:el.dataset.theme}));
const appearanceKeys = new Set([
  'theme','color1','color2','glass','motion','gradient','wallpaper','timerMinutes',
  ...['appearanceOptions','startOptions','widgetOptions'].flatMap(group => sections[group].map(([key])=>key))
]);
function resetPreferences(appearance) {
  apply(Object.fromEntries(Object.entries(defaults).filter(([key]) => appearanceKeys.has(key) === appearance)));
}
$('#reset').onclick = () => resetPreferences(false);
$('#resetAppearance').onclick = () => resetPreferences(true);
$('#appearance').addEventListener('beforetoggle',e => {
  if (e.newState === 'open') hideSuggestions();
});
$('#done').onclick = () => send('closeCurrent');
$('#engine').onclick = () => menu($('#engines').hidden);
document.addEventListener('pointerdown', e => { if (!e.target.closest('#engine,#engines')) menu(false); });

// Prefer Chromium's actual page icon, including sites with nonstandard icon paths.
const siteIcons = read('siteIcons', {});
function rememberIcon(tab) {
  if (!tab?.favicon || !tab.url || siteIcons[tab.url] === tab.favicon ||
      !links.some(([,url,logo]) => !logo && url === tab.url)) return;
  siteIcons[tab.url] = tab.favicon;
  while (Object.keys(siteIcons).length > 48) delete siteIcons[Object.keys(siteIcons)[0]];
  try { localStorage.setItem('siteIcons', JSON.stringify(siteIcons)); }
  catch { /* Keep the icon in memory if storage is full. */ }
  for (const b of all('#links .link')) {
    if (b.dataset.hint === tab.url) loadIcon(b.firstChild, tab.url);
  }
}

function loadIcon(tile, url) {
  if (document.readyState !== 'complete') {
    window.addEventListener('load', () => { if (tile.isConnected) loadIcon(tile,url); }, {once:true});
    return;
  }
  const origin = new URL(url).origin;
  function tryIcon(src) {
    const img = new Image();
    img.alt = '';
    img.referrerPolicy = 'no-referrer';
    img.decoding = 'async';
    img.onload = () => {
      const current = tile.querySelector('img');
      if (current && current.naturalWidth >= img.naturalWidth) return;
      if (origin === 'https://cinailo.com' && img.naturalWidth >= 192) img.className = 'cinailo';
      tile.replaceChildren(img);
    };
    img.src = src;
  }
  if (siteIcons[url]) tryIcon(siteIcons[url]);
  if (!origin.startsWith('https://')) return;
  if (!siteIcons[url]) tryIcon(origin + '/favicon.ico');
  const large = origin === 'https://cinailo.com' ? '/assets/icon-192.png?v=3' : '/apple-touch-icon.png';
  tryIcon(origin + large);
}

function renderLinks() {
  const container = $('#links');
  container.replaceChildren();
  [...links, ['Добавить','','plus']].forEach(([name,url,logo],i) => {
    const add = !url;
    const b = button(name, '<span class="tile glass"></span><span></span>',
      () => add ? edit(-1) : send('go',{url}));
    if (!add) {
      b.dataset.hint = url;
      b.setAttribute('aria-description','Изменить ярлык правой кнопкой мыши');
    }
    const tile = b.firstChild;
    if (logo === 'wiki') tile.innerHTML = '<b>W</b>';
    else if (logo) tile.innerHTML = icon(logo);
    else {
      tile.textContent = name[0].toUpperCase();
      loadIcon(tile, url);
    }
    if (add) tile.firstChild.classList.add('add');
    b.className = 'link';
    b.style.setProperty('--order',Math.min(i,8));
    b.lastChild.textContent = name;
    b.oncontextmenu = e => { e.preventDefault(); if (!add) edit(i); };
    container.append(b);
  });
  markPinned();
}
function edit(index) {
  editing = index;
  const [name,url] = links[index] || ['',''];
  $('#name').value = name;
  $('#url').value = url;
  $('#remove').hidden = index < 0;
  $('#editor').showModal();
}
function saveLinks() {
  localStorage.setItem('links',JSON.stringify(links));
  for (const url of Object.keys(siteIcons)) {
    if (!links.some(link => link[1] === url)) delete siteIcons[url];
  }
  try { localStorage.setItem('siteIcons', JSON.stringify(siteIcons)); }
  catch { /* Icons are optional. */ }
  for (const tab of state.tabs) rememberIcon(tab);
  $('#editor').close();
  renderLinks();
}
$('#cancel').onclick = () => $('#editor').close();
$('#remove').onclick = () => { links.splice(editing,1); saveLinks(); };
$('#editForm').onsubmit = e => {
  e.preventDefault();
  const url = destination($('#url').value, prefs.engine);
  const name = $('#name').value.trim();
  if (!name || !url) return;
  const link = [name,url,links[editing]?.[1] === url ? links[editing][2] : null];
  if (editing < 0) links.push(link);
  else links[editing] = link;
  saveLinks();
};
function markPinned() {
  const saved = links.some(link => link[1] === state.address);
  $('#pin').classList.toggle('saved', saved);
  $('#pin').disabled = !state.address || state.address.startsWith('file:');
  $('#pin').setAttribute('aria-label', saved ? 'Убрать со стартовой страницы' : 'Добавить на стартовую страницу');
}
$('#pin').onclick = () => {
  const index = links.findIndex(link => link[1] === state.address);
  if (index >= 0) links.splice(index,1);
  else links.push([state.tabs.find(tab => tab.id === state.active).title.slice(0,32), state.address]);
  saveLinks();
};

function createTab(id) {
  const el = document.createElement('div');
  el.id = 'tab'+id;
  el.className = 'tab entering';
  el.addEventListener('animationend', () => el.classList.remove('entering'), {once:true});
  el.setAttribute('role','tab');
  el.onkeydown = e => {
    if (e.target !== el) return;
    if (e.key === 'Delete') send('close',{id});
    if (e.key === 'Enter' || e.key === ' ') el.click();
    if (e.key === 'ArrowRight' || e.key === 'ArrowLeft') {
      e.preventDefault();
      const next = e.key === 'ArrowRight' ? el.nextElementSibling : el.previousElementSibling;
      if (next) {
        revealTab(next);
        next.click();
        next.focus();
      }
    }
  };
  el.innerHTML = '<i></i><span></span>';
  el.onclick = () => send('select',{id});
  el.onauxclick = e => { if (e.button === 1) send('close',{id}); };
  el.append(button('Закрыть вкладку',icon('close'), e => {
    e.stopPropagation();
    const neighbor = el.nextElementSibling || el.previousElementSibling;
    followMouse(e, id, neighbor?.id);
    send('close',{id});
  }));
  $('#tabs').append(el);
  return el;
}
function renderTab(tab,active) {
  const el = $('#tab'+tab.id) || createTab(tab.id);
  el.classList.toggle('active',active);
  el.setAttribute('aria-selected',active);
  el.tabIndex = active ? 0 : -1;
  if (el.dataset.hint !== tab.title) {
    el.dataset.hint = tab.title;
    el.querySelector('span').textContent = tab.title;
  }
  const glyph = tab.favicon || ({...libraryIcons,home:'moon.png', web:'globe', settings:'gear'})[tab.mode];
  if (el.dataset.glyph !== glyph) {
    el.dataset.glyph = glyph;
    const content = document.createElement('i');
    if (tab.favicon || tab.mode === 'home') {
      const img = new Image();
      img.alt = '';
      img.src = glyph;
      content.append(img);
    } else content.innerHTML = icon(glyph);
    el.firstChild.replaceWith(content);
  }
}
function addressMode() {
  $('#address').focus();
  $('#address').select();
}
function render(next) {
  const first = !state.active;
  const previousMode = state.mode;
  const changed = state.active !== next.active || state.mode !== next.mode;
  if (changed) {
    if ($('#appearance').matches(':popover-open')) $('#appearance').hidePopover();
    clearHint();
    hideSuggestions();
    if (state.mode === 'home') drafts.set(state.active,$('#query').value);
    $('#query').value = drafts.get(next.active) || '';
    menu(false);
    $('#editor').close();
    library.dismiss();
    voiceSearch.cancel();
    $('#voiceConsentDialog').close();
    $('#sitePermissionPanel').close();
    $('#address').blur();
  }
  const ids = new Set(next.tabs.map(t => t.id));
  const previous = new Map((state.tabs || []).map(t => [t.id,t]));
  for (const old of previous.values()) {
    if (!ids.has(old.id)) {
      $('#tab'+old.id).remove();
      drafts.delete(old.id);
    }
  }
  const oldActive = state.active;
  state = next;
  let sessionChanged = changed || previous.size !== ids.size;
  for (const tab of next.tabs) {
    const old = previous.get(tab.id);
    if (tab.favicon && old?.favicon !== tab.favicon) rememberIcon(tab);
    if (old?.url !== tab.url) sessionChanged = true;
    if (!old || old.mode !== tab.mode || old.title !== tab.title || old.favicon !== tab.favicon ||
        (oldActive !== next.active && (tab.id === oldActive || tab.id === next.active))) {
      renderTab(tab,tab.id === next.active);
    }
  }
  if (sessionChanged) saveSession();
  if (previous.size !== ids.size) tabRail.style.setProperty('--count', ids.size);
  let target = null;
  if (pointerTarget && performance.now() - pointerTarget.time > 600) pointerTarget = null;
  if (pointerTarget && previous.size !== ids.size) {
    const {closedId,targetId} = pointerTarget;
    pointerTarget = null;
    if (closedId && !ids.has(closedId)) target = document.getElementById(targetId)?.querySelector('button');
    if (!closedId && next.tabs.length > previous.size && next.mode === 'home') target = $('[data-action=new]');
  }
  if (changed || previous.size !== ids.size) {
    updateTabArrows();
    revealTab(target?.closest('.tab') || $('.tab.active'));
  }
  if (target) {
    const box = target.getBoundingClientRect();
    send('followPointer',{x:Math.round((box.x+box.width/2)*devicePixelRatio),
      y:Math.round((box.y+box.height/2)*devicePixelRatio)});
  }
  document.body.classList.toggle('web',next.mode === 'web');
  document.body.classList.toggle('libraryView',Object.hasOwn(libraryTitles,next.mode));
  $('#home').hidden = next.mode !== 'home';
  $('#settings').hidden = next.mode !== 'settings';
  library.show(next.mode,changed);
  if (changed) {
    scheduleClock();
    updateWidgets();
  }
  if (next.mode !== previousMode && (next.mode === 'settings' || previousMode === 'settings'))
    send('resources',{id:next.mode === 'settings' ? 1 : 0});
  if (first) prepareHome(next.mode === 'home');
  if (document.activeElement !== $('#address')) $('#address').value = next.address;
  $('#addressForm use').setAttribute('href', next.address ? '#globe' : '#search');
  $('[data-action=back]').disabled = !next.back;
  $('[data-action=forward]').disabled = !next.forward;
  const reload = $('[data-action=reload]');
  reload.disabled = next.mode !== 'web';
  reload.setAttribute('aria-label', next.busy ? 'Остановить' : 'Обновить (F5)');
  reload.firstChild.firstChild.setAttribute('href',next.busy ? '#close' : '#reload');
  $('.progress').hidden = !next.busy;
  const max = $('[data-action=max]');
  max.setAttribute('aria-label', next.maximized ? 'Восстановить' : 'Развернуть');
  max.querySelector('use').setAttribute('href',next.maximized ? '#restoreWindow' : '#maximize');
  markPinned();
}
all('[data-icon]').forEach(el => { el.innerHTML = icon(el.dataset.icon); });
all('[data-action]').forEach(el => el.onclick = event => {
  const action = el.dataset.action;
  if (action === 'new') followMouse(event);
  send(action === 'reload' && state.busy ? 'stop' : action);
});
const tabStrip = $('#tabs'), tabRail = $('#tabRail');
const arrows = [$('#tabsLeft'),$('#tabsRight')];
function updateTabArrows() {
  const count = tabStrip.children.length;
  const overflow = count * 92 + Math.max(0,count-1)*4 > tabRail.clientWidth + 1;
  for (const arrow of arrows) arrow.hidden = !overflow;
  arrows[0].disabled = tabStrip.scrollLeft < 1;
  arrows[1].disabled = tabStrip.scrollLeft + tabStrip.clientWidth >= tabStrip.scrollWidth - 1;
}
function revealTab(tab) {
  if (!tab) return;
  const start = tab.offsetLeft;
  const end = start + tab.offsetWidth;
  const left = tabStrip.scrollLeft;
  if (start < left) tabStrip.scrollLeft = start;
  else if (end > left + tabStrip.clientWidth) tabStrip.scrollLeft = end - tabStrip.clientWidth;
  updateTabArrows();
}
let railGoal = 0, lastWheel = 0;
function moveRail(delta) {
  const now = performance.now();
  if (now-lastWheel > 180) railGoal = tabStrip.scrollLeft;
  railGoal = Math.max(0,Math.min(tabStrip.scrollWidth-tabStrip.clientWidth,railGoal+delta));
  lastWheel = now;
  tabStrip.scrollTo({left:railGoal,behavior:motionEnabled() ? 'smooth' : 'instant'});
}
new ResizeObserver(() => {
  updateTabArrows();
  revealTab($('.tab.active'));
}).observe(tabRail);
tabStrip.addEventListener('scroll',updateTabArrows,{passive:true});
tabStrip.addEventListener('wheel',e => {
  if (tabStrip.scrollWidth <= tabStrip.clientWidth || e.ctrlKey) return;
  e.preventDefault();
  moveRail((e.deltaX || e.deltaY) * (e.deltaMode === 1 ? 28 : e.deltaMode === 2 ? tabStrip.clientWidth : 1));
},{passive:false});
arrows.forEach((b,i) => b.onclick = () => moveRail((i ? 1 : -1) * tabStrip.clientWidth * .72));
$('#gameToggle').onclick = () => apply({game:!prefs.game});
$('#address').onfocus = e => e.target.select();
$('#address').onblur = e => {
  if (e.relatedTarget !== $('#voiceAddress') && !voiceSearch.owns($('#address')))
    $('#address').value = state.address || '';
};
for (const id of ['query','address']) {
  const field = $('#'+id);
  field.form.onsubmit = e => {
    e.preventDefault();
    const selected = picks.get(field).list.querySelector('.selected');
    if (!picks.get(field).popup.hidden && selected) {
      selected.click();
      return;
    }
    const url = destination(field.value,prefs.engine);
    if (!url) return;
    if (eligibleQuery(field.value.trim()) && url === searchUrl(field.value.trim(),prefs.engine)) library.rememberQuery(field.value.trim());
    if (id === 'query') field.value = '';
    field.blur();
    send('go',{url});
  };
}
document.addEventListener('keydown', e => {
  if (e.key === 'Escape') {
    menu(false);
    hideSuggestions();
    $('#address').blur();
    if (state.busy) send('stop');
  }
});
function scheduleClock() {
  clearTimeout(clockTimer);
  if (!prefs.clock || state.mode !== 'home' || document.hidden) return;
  updateTime();
  clockTimer = setTimeout(scheduleClock,60010 - Date.now()%60000);
}
function updateTime() {
  const now = new Date();
  $('#clockDial').style.setProperty('--hour', (now.getHours()*30+now.getMinutes()/2)+'deg');
  $('#clockDial').style.setProperty('--minute', now.getMinutes()*6+'deg');
  $('#timeValue').textContent = now.toLocaleTimeString(prefs.hour12 ? 'en-US' : 'ru-RU',{hour:'2-digit',minute:'2-digit',hour12:prefs.hour12});
  const date = now.toLocaleDateString('ru-RU',{weekday:'long',day:'numeric',month:'long'});
  $('#date').textContent = date[0].toUpperCase()+date.slice(1);
}
const toggleCommands = createCommands();
const query = $('#query');
async function prepareHome(visible) {
  const home = $('#home');
  if (visible) query.focus({preventScroll:true});
  if (visible && motionEnabled()) {
    // Let WebView2 finish the first paint before starting the stagger.
    await document.fonts.ready;
    let last = await new Promise(requestAnimationFrame);
    for (let i=0, stable=0; i<10 && stable<4; i++) {
      const time = await new Promise(requestAnimationFrame);
      stable = time - last < 35 ? stable+1 : 0;
      last = time;
    }
  }
  home.classList.remove('starting');
}
const picks = new Map([
  [query,{popup:$('#matches'),list:$('#matches .matchRows')}],
  [$('#address'),{popup:$('#addressMatches'),list:$('#addressMatches .matchRows')}]
]);
let requestNumber = 0;
const suggestionCache = new Map();
const suggestionDelay = 60;
let noticeTimer;
function flashHint(message) {
  const notice = $('#browserNotice');
  notice.textContent = message;
  notice.hidden = false;
  clearTimeout(noticeTimer);
  noticeTimer = setTimeout(()=>{ notice.hidden = true; },2200);
}
function refreshSuggestions(field) {
  const box = picks.get(field);
  box.popup.hidden = !box.list.childElementCount;
  field.setAttribute('aria-expanded',!box.popup.hidden);
  if (field !== query) layout();
}
function clearSuggestions(field, redraw = true) {
  const box = picks.get(field);
  clearTimeout(box.wait);
  if (box.request && !box.wait) send('cancelSuggest');
  box.wait = 0;
  box.request = 0;
  box.list.replaceChildren();
  field.removeAttribute('aria-activedescendant');
  if (redraw) refreshSuggestions(field);
}
function hideSuggestions() {
  for (const field of picks.keys()) clearSuggestions(field);
}
function appendSuggestion(field, name, url, id, label, glyph, term) {
  const {list} = picks.get(field);
  const b = button(name,icon(glyph)+'<span></span><small></small>', () => {
    field.value = '';
    clearSuggestions(field);
    field.blur();
    if (term) library.rememberQuery(term);
    if (id) send('select',{id});
    else send('go',{url});
  });
  b.querySelector('span').textContent = name;
  b.querySelector('small').textContent = label;
  b.id = field.id+'-suggestion-'+list.childElementCount;
  b.setAttribute('role','option');
  b.setAttribute('aria-selected','false');
  b.onpointerdown = e => e.preventDefault();
  list.append(b);
}
function showSuggestions(field, typed) {
  clearSuggestions(field,false);
  const value = field.value.trim();
  if (!value) { refreshSuggestions(field); return; }
  const text = value.toLowerCase(), seen = new Set();
  if (prefs.suggest) {
    const pages = (state.tabs || []).filter(t => t.url).map(t => [t.title,t.url,t.id]);
    const saved = library.bookmarks.map(t=>[t.title,t.url,'Закладка']);
    const visited = library.suggestions(text).map(t=>[t.title,t.url,'История']);
    for (const [name,url,id] of [...pages,...links,...saved,...visited]) {
      if (seen.has(url) || !(name+' '+url).toLowerCase().includes(text)) continue;
      seen.add(url);
      appendSuggestion(field,name,url,typeof id === 'number' ? id : null,typeof id === 'number' ? 'К вкладке' : typeof id === 'string' && ['Закладка','История'].includes(id) ? id : 'Ярлык',
        typeof id === 'number' ? 'layers' : 'star');
      if (seen.size === 3) break;
    }
  }
  const box = picks.get(field);
  if (typed && eligibleQuery(value) && (prefs.suggest || prefs.onlineSuggest)) {
    box.value = value;
    box.provider = prefs.engine;
    appendSuggestion(field,value,searchUrl(value,prefs.engine),null,'Поиск','search',value);
    const cached = suggestionCache.get(box.provider+'|'+text);
    const fresh = cached && Date.now() - cached.time < 300000;
    const previous = prefs.onlineSuggest && !fresh && [...suggestionCache.entries()].reverse().find(([key,item]) =>
      key.startsWith(box.provider+'|') && text.startsWith(key.split('|')[1]) && Date.now() - item.time < 300000)?.[1];
    const recent = prefs.suggest ? library.queryMatches(text) : [];
    const remote = prefs.onlineSuggest ? (fresh ? cached.items : previous?.items || []) : [];
    appendRemote(field,box,[...recent,...remote],text);
    if (prefs.onlineSuggest && !fresh) {
      box.request = ++requestNumber;
      box.wait = setTimeout(() => {
        box.wait = 0;
        send('suggest',{id:box.request,url:value,provider:box.provider});
      },suggestionDelay);
    }
  }
  refreshSuggestions(field);
}
function acceptSuggestions(data) {
  const field = document.activeElement;
  const box = picks.get(field);
  if (!box || box.request !== data.suggestionId || field.value.trim() !== box.value ||
      prefs.engine !== box.provider || !prefs.onlineSuggest) return;
  box.request = 0;
  suggestionCache.set(box.provider+'|'+box.value.toLowerCase(), {items:data.items,time:Date.now()});
  if (suggestionCache.size > 80) suggestionCache.delete(suggestionCache.keys().next().value);
  const selected = box.list.querySelector('.selected')?.getAttribute('aria-label');
  showSuggestions(field,true);
  if (selected) {
    const option = [...box.list.children].find(b => b.getAttribute('aria-label') === selected);
    if (option) {
      option.classList.add('selected');
      option.setAttribute('aria-selected','true');
      field.setAttribute('aria-activedescendant',option.id);
    }
  }
}
function appendRemote(field, box, items, prefix) {
  const names = new Set([prefix]);
  for (const text of items) {
    const key = text.toLowerCase();
    if (!eligibleQuery(text) || names.has(key)) continue;
    if (!key.startsWith(prefix) && !suggestionCache.has(box.provider+'|'+prefix)) continue;
    names.add(key);
    appendSuggestion(field,text,searchUrl(text,box.provider),null,providers[box.provider],'search',text);
    if (names.size === 6) break;
  }
}
for (const [field,{list,popup}] of picks) {
  field.addEventListener('focus',() => showSuggestions(field,false));
  field.addEventListener('input',e => { if (!e.isComposing) showSuggestions(field,true); });
  field.addEventListener('blur',() => clearSuggestions(field));
  field.addEventListener('compositionend',() => showSuggestions(field,true));
  field.addEventListener('keydown',e => {
    if (popup.hidden || !['ArrowUp','ArrowDown'].includes(e.key)) return;
    e.preventDefault();
    const items = [...list.children];
    const old = items.findIndex(b => b.classList.contains('selected'));
    const index = e.key === 'ArrowDown' ? (old+1)%items.length : old <= 0 ? items.length-1 : old-1;
    items.forEach((b,i) => {
      b.classList.toggle('selected',i === index);
      b.setAttribute('aria-selected',i === index);
    });
    field.setAttribute('aria-activedescendant',items[index].id);
    items[index].scrollIntoView({block:'nearest'});
  });
}
bridge.addEventListener('message', ({data}) => {
  if ('suggestionId' in data) acceptSuggestions(data);
  else if (data.visit) library.record(data.visit);
  else if (data.bookmark) library.addBookmark(data.bookmark);
  else if ('downloadCount' in data) library.downloads(data.downloads,data.downloadCount);
  else if (data.libraryStatus) library.status(data.libraryStatus);
  else if (data.voiceReady) voiceSearch.ready(data.voiceReady);
  else if (data.voiceResult) voiceSearch.result(data);
  else if (data.updateStatus) $('#updateStatus').textContent = data.updateStatus;
  else if (data.permissions) renderSitePermissions(data.permissions);
  else if (data.resources) renderResources(data.resources);
  else if ('commands' in data) toggleCommands(data.commands);
  else if (data.pin) $('#pin').click();
  else if (data.focus) addressMode();
  else render(data);
});
function renderResources(data) {
  $('#usageCpu').textContent = data.cpu === null ? '—' : data.cpu.toLocaleString('ru-RU')+'%';
  $('#usageRam').textContent = data.memory.toLocaleString('ru-RU')+' МБ';
  const lines = [];
  if (prefs.game && prefs.cpuLimit) {
    if (data.cap !== prefs.cpuLimit) lines.push('Windows не применил выбранный лимит CPU.');
    else if (data.capped < data.processes) lines.push('CPU: '+data.cap+'% для '+data.capped+' из '+data.processes+' процессов.');
    else lines.push('Лимит CPU: '+data.cap+'%.');
  }
  if (prefs.game && prefs.ramLimit) {
    if (data.above) lines.push('Память выше бюджета. Выгружаются подходящие фоновые вкладки.');
    if (data.suspendedTabs) lines.push('Выгружено вкладок: '+data.suspendedTabs+'.');
  }
  $('#resourceStatus').textContent = lines.join(' ');
  $('#resourceStatus').hidden = !lines.length;
}
const updateWidgets = makeWidgets();
makeSettings();
const library = createLibrary();
const personalWallpaper = makePersonalWallpaper();
const voiceSearch = makeVoiceSearch();
$('#voicePolicy').onchange = e => apply({voiceConsent:e.target.value});
$('#managePermissions').onclick = () => {
  $('#sitePermissionPanel').showModal();
  send('permissionsList');
};
const searchBox = $('#searchForm');
searchBox.onpointermove = event => {
  if (!motionEnabled() || !prefs.glass) return;
  const x = event.clientX - searchBox.getBoundingClientRect().left;
  searchBox.style.setProperty('--shine', x+'px');
};
apply();
renderLinks();
document.addEventListener('visibilitychange',() => { scheduleClock(); updateWidgets(); });
reduced.addEventListener('change',()=>apply());
window.addEventListener('resize',layout);
send('ready', prefs.restore ? read('session',{}) : {});
