'use strict';

const libraryTitles = {history:'История',downloads:'Загрузки',bookmarks:'Закладки'};
const libraryIcons = {history:'libraryIcon',downloads:'download',bookmarks:'star'};
const dateFormat = new Intl.DateTimeFormat('ru-RU',{dateStyle:'medium',timeStyle:'short'});

function createLibrary() {
  const panel = $('#library'), rows = $('#libraryItems'), filter = $('#libraryFilter');
  const bookmarkDialog = $('#bookmarkEditor'), clearDialog = $('#historyClear');
  const bookmarks = read('bookmarks',[]);
  let visits = read('visits',[]);
  let queries = read('recentQueries',[]);
  let downloads = [];
  let downloadCount = 0;
  let editing;

  function status(message = '') {
    $('#libraryStatus').textContent = message;
    $('#libraryStatus').hidden = !message;
  }
  function save(key, data) {
    try { localStorage.setItem(key,JSON.stringify(data)); }
    catch { status('Не удалось сохранить изменения. В профиле может не хватать места.'); }
  }
  function openBookmark(record) {
    editing = record;
    $('#bookmarkName').value = record?.title || '';
    $('#bookmarkUrl').value = record?.url || '';
    $('#bookmarkUrl').setCustomValidity('');
    bookmarkDialog.showModal();
  }
  function bytes(size) {
    if (size >= 1048576) return (size/1048576).toLocaleString('ru-RU',{maximumFractionDigits:1})+' МБ';
    return size >= 1024 ? Math.round(size/1024)+' КБ' : size+' Б';
  }
  function render() {
    if (panel.hidden) return;
    const mode = state.mode;
    const text = filter.value.trim().toLocaleLowerCase('ru-RU');
    const source = mode === 'history' ? visits : mode === 'bookmarks' ? bookmarks : downloads;
    const visible = source.filter(entry => ((entry.title || entry.name || '')+' '+(entry.url || '')).toLocaleLowerCase('ru-RU').includes(text));
    const active = document.activeElement;
    const focused = rows.contains(active) ? active.dataset.focus : null;
    const view = document.createDocumentFragment();
    for (const entry of visible.slice(0,200)) {
      const row = document.createElement('article');
      row.className = 'libraryRow';
      const actions = document.createElement('div');
      actions.className = 'libraryButtons';
      function action(label, key, run) {
        const element = button(label,'',run);
        element.textContent = label;
        element.dataset.focus = entry.id+'-'+key;
        actions.append(element);
      }
      const main = document.createElement(mode === 'downloads' ? 'div' : 'button');
      main.className = 'libraryEntry';
      const title = document.createElement('strong');
      const detail = document.createElement('small');
      title.textContent = entry.title || entry.name || entry.url || 'Файл';
      main.append(title,detail);
      if (mode === 'downloads') {
        const states = {active:'Загружается',done:'Готово',interrupted:'Прервана',cancelled:'Отменена'};
        detail.textContent = (states[entry.state] || '') + (entry.received ? ' · '+bytes(entry.received) : '') +
          (entry.state === 'active' && entry.total ? ' из '+bytes(entry.total) : '');
        if (entry.state === 'active') {
          const progress = document.createElement('progress');
          if (entry.total) { progress.max = entry.total; progress.value = entry.received; }
          progress.setAttribute('aria-label','Ход загрузки');
          main.append(progress);
          action('Отменить','cancel',()=>send('cancelDownload',{url:entry.id}));
        } else {
          if (entry.state === 'done') action('Показать в папке','reveal',()=>send('showDownload',{url:entry.id}));
          action('Убрать из списка','remove',()=>send('removeDownload',{url:entry.id}));
        }
      } else {
        detail.textContent = entry.url + (mode==='history' ? ' · '+dateFormat.format(entry.time) : '');
        main.dataset.focus = entry.id+'-open';
        main.onclick = () => send('go',{url:entry.url});
        if (mode==='bookmarks') action('Изменить','edit',()=>openBookmark(entry));
        action('Убрать','remove',()=>{
          source.splice(source.indexOf(entry),1);
          save(mode === 'history' ? 'visits' : 'bookmarks',source);
          render();
        });
      }
      row.append(main,actions);
      view.append(row);
    }
    const empty = document.createElement('p');
    empty.className = 'libraryEmpty';
    if (!visible.length) {
      empty.textContent = text ? 'Ничего не найдено.' : {
        history:'Новые посещения появятся здесь.', downloads:'Загрузок пока нет.', bookmarks:'Добавьте первую закладку.'
      }[mode];
      view.append(empty);
    } else if (visible.length > 200) {
      empty.textContent = 'Показано 200 записей. Уточните поиск, чтобы увидеть остальные.';
      view.append(empty);
    }
    rows.replaceChildren(view);
    if (focused) [...rows.querySelectorAll('[data-focus]')].find(el => el.dataset.focus === focused)?.focus({preventScroll:true});
  }
  filter.oninput = render;
  $('#addBookmark').onclick = () => openBookmark();
  $('#cancelBookmark').onclick = () => bookmarkDialog.close();
  $('#bookmarkUrl').oninput = e => e.target.setCustomValidity('');
  $('#bookmarkForm').onsubmit = e => {
    e.preventDefault();
    const field = $('#bookmarkUrl');
    const value = field.value.trim();
    const address = /^https?:\/\//i.test(value) ? value : 'https://'+value;
    let url;
    try {
      url = new URL(address);
      if (!/^https?:$/.test(url.protocol) || url.username || url.password || !url.hostname) throw Error();
    } catch { field.setCustomValidity('Введите адрес сайта.'); field.reportValidity(); return; }
    addBookmark({url:url.href,title:$('#bookmarkName').value.trim()},editing);
    bookmarkDialog.close();
  };
  $('#clearHistory').onclick = () => clearDialog.showModal();
  $('#cancelClear').onclick = () => clearDialog.close();
  $('#clearHistoryForm').onsubmit = e => {
    e.preventDefault();
    const period = $('#clearPeriod').value;
    const since = period === 'all' ? 0 : Date.now()-Number(period)*3600000;
    visits = visits.filter(entry => entry.time < since);
    queries = queries.filter(entry => entry.time < since);
    save('recentQueries',queries);
    save('visits',visits);
    clearDialog.close();
    render();
  };
  function addBookmark(data, target) {
    const existing = bookmarks.find(b => b.url === data.url);
    const entry = target || existing || {id:crypto.randomUUID()};
    if (target && existing && target !== existing) bookmarks.splice(bookmarks.indexOf(existing),1);
    entry.title = (data.title || data.url).slice(0,120);
    entry.url = data.url;
    if (!target && !existing) bookmarks.unshift(entry);
    save('bookmarks',bookmarks);
    if (state.mode === 'bookmarks') render();
    else flashHint('Закладка сохранена');
  }
  function record(visit) {
    if (visit.url.length > 2048) return;
    const time = Date.now();
    const last = visits[0];
    const record = {id:last?.url === visit.url ? last.id : crypto.randomUUID(),
      url:visit.url, title:(visit.title || visit.url).slice(0,180), time};
    if (last?.url === visit.url) visits[0] = record;
    else visits.unshift(record);
    visits.length = Math.min(visits.length,1200);
    save('visits',visits);
    if (state.mode === 'history') render();
  }
  return {
    addBookmark, record, bookmarks,
    rememberQuery(text) {
      queries = [{text,time:Date.now()},...queries.filter(q=>q.text.toLowerCase()!==text.toLowerCase())].slice(0,60);
      save('recentQueries',queries);
    },
    queryMatches(prefix) {
      return queries.filter(q=>q.text.toLowerCase().startsWith(prefix)).map(q=>q.text).slice(0,5);
    },
    suggestions(value) {
      const prior = [];
      for (const visit of visits) {
        if (visit.title.toLowerCase().includes(value) || visit.url.toLowerCase().includes(value)) prior.push(visit);
        if (prior.length >= 6) break;
      }
      return prior;
    },
    downloads(data,count) {
      const button = $('#libraryButton');
      if (count > downloadCount) flashHint('Загрузка началась · Ctrl+J');
      downloadCount = count;
      button.dataset.downloadCount = count || '';
      button.setAttribute('aria-label',count ? 'Библиотека. Активных загрузок: '+count : 'Библиотека (Ctrl+H)');
      if (data) { downloads = data; if (state.mode === 'downloads') render(); }
    },
    show(mode,changed) {
      panel.hidden = !Object.hasOwn(libraryTitles,mode);
      if (panel.hidden || !changed) return;
      filter.value = '';
      panel.scrollTop = 0;
      status();
      $('#libraryTitle').textContent = libraryTitles[mode];
      $('#addBookmark').hidden = mode !== 'bookmarks';
      $('#clearHistory').hidden = mode !== 'history';
      all('.libraryNav button').forEach(b=>b.setAttribute('aria-pressed', b.dataset.action===mode));
      if (mode === 'downloads') send('downloadList');
      render();
    },
    dismiss() { bookmarkDialog.close(); clearDialog.close(); },
    status
  };
}
