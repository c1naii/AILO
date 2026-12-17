'use strict';

const wallpapers = { aurora:'Сияние', pearl:'Опал', plain:'Чистый' };
const webDefaults = {
  zoom:100, muted:false, autoUpdate:true, gestures:true, scripts:true, statusBar:true, siteTheme:'auto',
  autofill:true, passwords:false, tracking:'balanced', blockNotifications:false,
  blockLocation:false, blockMedia:false, blockMicrophone:false, voiceConsent:'ask', game:false, gameMute:false, cpuLimit:0, ramLimit:0
};
const extraDefaults = {
  ...webDefaults, wallpaper:'aurora', clock:false, showLinks:true, showNames:true, restore:false,
  voiceDevice:null, voiceDeviceName:'', voiceLanguage:'ru',
  compact:false, showLogo:true, hour12:false, suggest:true, onlineSuggest:true,
  clockStyle:'classic', timerWidget:false, notesWidget:false, timerMode:'countdown',
  timerMinutes:25, gameEffects:true
};
const sections = {
  appearanceOptions:[['compact','Компактная верхняя панель']],
  startOptions:[
    ['showLogo','Название AILO'], ['showLinks','Быстрые ссылки'], ['showNames','Подписи ярлыков'],
    ['clock','Часы и дата'], ['hour12','12-часовой формат']
  ],
  launchOptions:[
    ['autoUpdate','Автоматически обновлять AILO','Проверенный выпуск устанавливается после обычного выхода.'],
    ['suggest','Подсказывать вкладки и ярлыки'],
    ['onlineSuggest','Популярные запросы','При вводе запроса часть текста отправляется выбранному поисковику. Адреса сайтов не отправляются.'],
    ['restore','Восстанавливать вкладки','Адреса сохраняются на этом ПК. Фоновые страницы загрузятся при первом выборе.']
  ],
  widgetOptions:[
    ['clockStyle','Вид часов','',clockStyles],
    ['timerWidget','Таймер на новой вкладке'],
    ['timerMode','Режим таймера','Фокус чередует 25 минут работы и 5 минут отдыха.',timerKinds],
    ['notesWidget','Заметка на новой вкладке','Текст сохраняется на этом ПК.']
  ],
  gameOptions:[
    ['game','Игровой режим','Фоновые вкладки быстрее переходят в режим экономии памяти.'],
    ['gameEffects','Уменьшать эффекты','Выключает размытие и анимации, пока включён игровой режим.'],
    ['gameMute','Отключать звук фоновых вкладок'],
    ['cpuLimit','Лимит CPU, %','От 5 до 100. Значение 0 отключает лимит.',{min:0,max:100,step:1}],
    ['ramLimit','Бюджет памяти, МБ','При превышении выгружаются давно неактивные страницы. При возврате они загружаются заново. 0 отключает бюджет.',{min:0,max:32768,step:1}]
  ],
  siteOptions:[
    ['zoom','Масштаб страниц','Применяется ко всем вкладкам.',[50,67,75,80,90,100,110,125,150,175,200].map(n=>[n,n+'%'])],
    ['siteTheme','Тема сайтов','Для сайтов с поддержкой системной темы.',[['auto','Как в Windows'],['dark','Тёмная'],['light','Светлая']]],
    ['muted','Отключить звук на сайтах'],
    ['gestures','Навигация жестами','Переход назад и вперёд смахиванием.'],
    ['statusBar','Показывать адрес при наведении на ссылку'],
    ['scripts','Разрешить JavaScript','После перезагрузки страницы. Без скриптов часть сайтов может работать некорректно.']
  ],
  privacyOptions:[
    ['tracking','Защита от отслеживания','Строгий режим может ограничить работу некоторых сайтов.',[['basic','Базовая'],['balanced','Сбалансированная'],['strict','Строгая']]],
    ['autofill','Автозаполнение форм'],
    ['passwords','Предлагать сохранение паролей','Данными управляет WebView2 в профиле AILO.'],
    ['blockNotifications','Блокировать запросы уведомлений'],
    ['blockLocation','Блокировать геолокацию','Отклоняет новые запросы сайтов независимо от их сохранённых разрешений.'],
    ['blockMicrophone','Блокировать микрофон','Действует для сайтов и голосового поиска AILO.'],
    ['blockMedia','Блокировать запросы камеры']
  ]
};
const shortcuts = [
  ['Меню AILO и поиск вкладок','Ctrl K'],['Открыть вкладку','Ctrl T'],['Закрыть вкладку','Ctrl W'],
  ['Вернуть закрытую страницу','Ctrl Shift T'],['Закрепить или убрать ярлык','Ctrl D'],
  ['Выделить адрес','Ctrl L'],['Следующая вкладка','Ctrl Tab'],['Предыдущая вкладка','Ctrl Shift Tab'],
  ['Вернуться назад','Alt ←'],['Перейти вперёд','Alt →'],['Обновить','Ctrl R'],['Настройки','Ctrl ,']
];

function makeSettings() {
  for (const [group, rows] of Object.entries(sections)) {
    for (const [key,label,hint,choices] of rows) {
      const row = document.createElement('label');
      row.className = 'row';
      const text = document.createElement('span');
      text.textContent = label;
      if (hint) {
        const small = document.createElement('small');
        small.textContent = hint;
        text.append(small);
      }
      const numeric = choices && !Array.isArray(choices);
      const input = document.createElement(choices && !numeric ? 'select' : 'input');
      input.id = key;
      if (numeric) {
        input.type = 'number';
        Object.assign(input,choices);
      } else if (choices) {
        for (const [value,name] of choices) input.add(new Option(name,value));
      } else {
        input.type = 'checkbox';
        input.setAttribute('role','switch');
      }
      input.onchange = () => {
        if (numeric) {
          const value = Math.max(0,Math.min(choices.max,Math.round(Number(input.value) || 0)));
          apply({[key]:value ? Math.max(value,key === 'cpuLimit' ? 5 : 256) : 0});
        } else apply({[key]:!choices ? input.checked : key === 'zoom' ? Number(input.value) : input.value});
      };
      row.append(text,input);
      $('#'+group).append(row);
    }
  }
  for (const [key,label] of Object.entries(wallpapers)) {
    const b = button(label,'<i></i><span>'+label+'</span>', () => apply({wallpaper:key}));
    b.dataset.wall = key;
    $('#walls').append(b);
  }
  for (const [name,keys] of shortcuts) {
    const row = document.createElement('div');
    row.className = 'row';
    row.innerHTML = '<span>'+name+'</span><kbd>'+keys+'</kbd>';
    $('#shortcuts').append(row);
  }
  const articles = [...all('#settings article')];
  const filter = $('#filter');
  const scroller = $('#settings');
  function highlight() {
    const first = articles.findLast(el => !el.hidden && el.getBoundingClientRect().top <= $('.heading').getBoundingClientRect().bottom + 80);
    const last = articles.findLast(el => !el.hidden);
    const active = scroller.scrollTop > 0 && scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 2 ? last : first;
    [...$('#categories').children].forEach((el,i) => el.classList.toggle('selected',articles[i] === (active || articles.find(a => !a.hidden))));
  }
  function search() {
    const query = filter.value.trim().toLowerCase();
    articles.forEach(article => {
      const titleMatch = article.querySelector('h3').textContent.toLowerCase().includes(query);
      const rows = [...article.querySelectorAll('.row')];
      rows.forEach(row => {
        const label = row.textContent + ' ' + (row.getAttribute('aria-label') || '');
        row.hidden = !titleMatch && !label.toLowerCase().includes(query);
      });
      article.hidden = rows.every(row => row.hidden);
    });
    $('#empty').hidden = articles.some(article => !article.hidden);
    scroller.scrollTop = 0;
    highlight();
  }
  articles.forEach((article,i) => {
    const title = article.querySelector('h3').textContent;
    const b = button(title,icon(article.dataset.glyph)+title, () => {
      if (filter.value) { filter.value = ''; search(); }
      article.scrollIntoView({behavior:motionEnabled() ? 'smooth':'instant',block:'start'});
    });
    if (!i) b.classList.add('selected');
    $('#categories').append(b);
  });
  filter.oninput = search;
  scroller.addEventListener('scroll',highlight,{passive:true});
}

let lastOptions = '';
function applyExtra() {
  const wall = $('#wall');
  const name = prefs.wallpaper;
  if (name !== wall.dataset.wall) {
    if (wall.dataset.wall && motionEnabled()) {
      const fade = document.createElement('div');
      fade.className = 'previous';
      fade.dataset.wall = wall.dataset.wall;
      fade.style.setProperty('--personal-wall',wall.style.getPropertyValue('--personal-wall'));
      wall.after(fade);
      fade.animate([{opacity:1},{opacity:0}],{duration:420,easing:'ease-in-out'}).finished.then(()=>fade.remove(),()=>fade.remove());
    }
    wall.dataset.wall = name;
  }
  wall.style.setProperty('--personal-wall',personalWallpaper.imageFor(name));
  if (!motionEnabled()) {
    all('.previous').forEach(el => el.remove());
    document.getAnimations().forEach(animation => animation.cancel());
  }
  all('#walls button').forEach(el => el.setAttribute('aria-pressed',el.dataset.wall === prefs.wallpaper));
  for (const rows of Object.values(sections)) {
    for (const [key] of rows) {
      const input = $('#'+key);
      if (input.type === 'checkbox') input.checked = prefs[key];
      else input.value = prefs[key];
    }
  }
  root.classList.toggle('compact',prefs.compact);
  root.classList.toggle('noNames',!prefs.showNames);
  $('#links').hidden = !prefs.showLinks;
  $('#showNames').disabled = !prefs.showLinks;
  $('#timepiece').hidden = !prefs.clock;
  $('#widgetTools').hidden = !prefs.clock && !prefs.timerWidget && !prefs.notesWidget;
  updateWidgets();
  voiceSearch.configure();
  $('#gameToggle').setAttribute('aria-pressed', prefs.game);
  for (const id of ['cpuLimit','ramLimit']) $('#'+id).disabled = !prefs.game;
  if (!prefs.game) $('#resourceStatus').hidden = true;
  $('#hour12').disabled = !prefs.clock;
  $('h1').hidden = !prefs.showLogo;
  scheduleClock();
  const options = Object.fromEntries(Object.keys(webDefaults).map(key => [key,prefs[key]]));
  const snapshot = JSON.stringify(options);
  if (snapshot !== lastOptions) {
    send('configure',{prefs:options});
    lastOptions = snapshot;
  }
  if (!prefs.restore) localStorage.removeItem('session');
  else if (state.tabs) saveSession();
}

function saveSession() {
  if (!prefs.restore) return;
  const pages = state.tabs.filter(t => t.url);
  const index = pages.findIndex(t => t.id === state.active);
  const previous = read('session',{});
  const session = {urls:pages.map(t => t.url),id:index < 0 ? previous.id || 0 : index};
  const data = JSON.stringify(session);
  if (localStorage.getItem('session') !== data) {
    try { localStorage.setItem('session',data); }
    catch { localStorage.removeItem('session'); }
  }
}

function createCommands() {
  const dialog = $('#commands'), find = $('#find'), results = $('#results');
  let selected = 0;
  function highlight() {
    [...results.children].forEach((el,i)=>el.classList.toggle('selected', i === selected));
    results.children[selected]?.scrollIntoView({block:'nearest'});
  }
  function fill() {
    results.replaceChildren();
    selected = 0;
    const query = find.value.toLowerCase().trim();
    function entry(label,glyph,hint,run,url='') {
      if (!(label+' '+url).toLowerCase().includes(query)) return;
      const b = button(label, icon(glyph)+'<span></span><small></small>', () => { dialog.close(); run(); });
      b.querySelector('span').textContent = label;
      b.querySelector('small').textContent = hint;
      results.append(b);
    }
    const web = state.mode === 'web';
    entry('Новая вкладка','plus','Ctrl T',()=>send('new'));
    if (state.canReopen) entry('Вернуть закрытую страницу','reload','Ctrl Shift T',()=>send('reopen'));
    if (web) {
      entry('Найти на странице','search','Ctrl F',()=>send('findPage'));
      entry('Дублировать вкладку','layers','',()=>send('duplicate'));
      entry($('#pin').getAttribute('aria-label'),'star','Ctrl D',()=>send('pin'));
    }
    entry('История','libraryIcon','Ctrl H',()=>send('history'));
    entry('Загрузки','download','Ctrl J',()=>send('downloads'));
    entry('Закладки','star','Ctrl Shift O',()=>send('bookmarks'));
    if (web) entry('Добавить в закладки','star','Ctrl Shift D',()=>send('saveBookmark'));
    entry('Настройки','gear','Ctrl ,',()=>send('settings'));
    entry(prefs.game ? 'Выключить игровой режим' : 'Включить игровой режим','gamepad','',()=>apply({game:!prefs.game}));
    if (state.mode === 'home') entry('Оформление','brush','',()=>$('#appearance').showPopover());
    entry(prefs.muted ? 'Включить звук сайтов':'Отключить звук сайтов','globe','',()=>apply({muted:!prefs.muted}));
    for (const t of state.tabs) {
      entry(t.title,'layers',t.id === state.active ? 'Активна' : 'Вкладка',()=>send('select',{id:t.id}),t.url);
    }
    if (!results.childElementCount) results.textContent = 'Ничего не найдено';
    highlight();
  }
  find.oninput = fill;
  find.onkeydown = e => {
    const n = results.children.length;
    if (!n) return;
    if (e.key === 'Enter') results.children[selected].click();
    if (['ArrowDown','ArrowUp'].includes(e.key)) {
      e.preventDefault();
      selected = (selected + (e.key === 'ArrowDown' ? 1 : -1) + n) % n;
      highlight();
    }
  };
  dialog.onclose = () => send('dismiss');
  dialog.onclick = e => { if (e.target === dialog) dialog.close(); };
  return show => {
    if (!show) { dialog.close(); return; }
    $('#editor').close();
    menu(false);
    find.value = '';
    dialog.showModal();
    fill();
    find.focus();
  };
}
