'use strict';

const timerKinds = [['countdown','Обратный отсчёт'], ['focus','Фокус 25 / 5'], ['stopwatch','Секундомер']];
const clockStyles = [['classic','Обычные'], ['compact','Компактные'], ['dial','Со стрелками']];

function makeWidgets() {
  const panel = $('#timerPanel'), kind = $('#timerKind'), length = $('#timerLength');
  const start = $('#timerStart'), output = $('#timerOutput'), badge = $('#openTimer span');
  let timer = read('timerState', null);
  let tick;
  for (const [value,name] of timerKinds) kind.add(new Option(name,value));

  function limit(phase) {
    return prefs.timerMode === 'focus' ? (phase === 'break' ? 5 : 25) * 60000 : prefs.timerMinutes * 60000;
  }
  function fresh(phase = 'work') {
    return {mode:prefs.timerMode, minutes:prefs.timerMinutes, phase, elapsed:0, since:0, done:false};
  }
  function save() { localStorage.setItem('timerState',JSON.stringify(timer)); }
  function refresh() {
    clearTimeout(tick);
    const stopwatch = timer.mode === 'stopwatch';
    let value = timer.elapsed + (timer.since ? Math.max(0,Date.now()-timer.since) : 0);
    if (!stopwatch && value >= limit(timer.phase)) {
      timer.elapsed = limit(timer.phase);
      timer.since = 0;
      timer.done = true;
      save();
    }
    const seconds = stopwatch ? Math.floor(value/1000) : Math.ceil(Math.max(0,limit(timer.phase)-value)/1000);
    const text = Math.floor(seconds/60) + ':' + String(seconds%60).padStart(2,'0');
    if (output.textContent !== text) output.textContent = text;
    $('#timerTitle').textContent = timer.mode === 'focus' ? (timer.phase === 'break' ? 'Перерыв' : 'Фокус') :
      stopwatch ? 'Секундомер' : 'Таймер';
    const badgeText = timer.done ? 'Время вышло' : text;
    if (badge.textContent !== badgeText) {
      badge.textContent = badgeText;
      $('#openTimer').setAttribute('aria-label', $('#timerTitle').textContent + ' · ' + badgeText);
    }
    $('#openTimer').classList.toggle('finished', timer.done);
    start.textContent = timer.since ? 'Пауза' : timer.done && timer.mode === 'focus' ?
      (timer.phase === 'work' ? 'Начать перерыв' : 'Начать фокус') : timer.elapsed && !timer.done ? 'Продолжить' : 'Старт';
    if (timer.since && (panel.open || (prefs.timerWidget && state.mode === 'home' && !document.hidden))) {
      tick = setTimeout(refresh, Math.max(50,1010 - value%1000));
    }
  }
  start.onclick = () => {
    refresh();
    if (timer.since) {
      timer.elapsed += Date.now()-timer.since;
      timer.since = 0;
    } else {
      if (timer.done) timer = fresh(timer.mode === 'focus' && timer.phase === 'work' ? 'break' : 'work');
      timer.since = Date.now();
    }
    save();
    refresh();
  };
  $('#timerReset').onclick = () => { timer = fresh(); save(); refresh(); };
  kind.onchange = () => apply({timerMode:kind.value});
  length.onchange = () => apply({timerMinutes:Math.max(1,Math.min(180,Number(length.value)||25))});
  $('#openTimer').onclick = () => { panel.showModal(); refresh(); };
  makeNotes();
  document.addEventListener('visibilitychange',refresh);
  return () => {
    if (!timer || timer.mode !== prefs.timerMode || (timer.mode === 'countdown' && timer.minutes !== prefs.timerMinutes)) {
      timer = fresh();
      save();
    }
    kind.value = prefs.timerMode;
    length.value = prefs.timerMinutes;
    $('#timerLengthRow').hidden = prefs.timerMode !== 'countdown';
    $('#timepiece').dataset.style = prefs.clockStyle;
    $('#clockStyle').disabled = !prefs.clock;
    $('#clockDial').hidden = prefs.clockStyle !== 'dial';
    $('#openTimer').hidden = !prefs.timerWidget;
    $('#openNotes').hidden = !prefs.notesWidget;
    refresh();
  };
}

function makeNotes() {
  const panel = $('#notesPanel'), list = $('#noteList'), search = $('#noteSearch');
  const title = $('#noteTitleInput'), text = $('#noteText'), editor = $('#noteEditor');
  const pin = $('#notePin'), status = $('#noteStatus');
  let notes = read('notes',null);
  if (!Array.isArray(notes)) {
    const legacy = read('note','');
    notes = legacy ? [{id:crypto.randomUUID(),title:'',text:legacy,pinned:false,updated:Date.now()}] : [];
    save();
  }
  let active;
  function save() { localStorage.setItem('notes',JSON.stringify(notes)); }
  function noteName(note) { return note.title || note.text.split('\n')[0].trim().slice(0,40) || 'Без названия'; }
  function renderList() {
    const filter = search.value.trim().toLocaleLowerCase('ru-RU');
    const ordered = notes.filter(n => (n.title+' '+n.text).toLocaleLowerCase('ru-RU').includes(filter))
      .sort((a,b) => Number(b.pinned)-Number(a.pinned) || b.updated-a.updated);
    list.replaceChildren();
    for (const note of ordered) {
      const row = button(noteName(note),'',()=>select(note));
      row.textContent = (note.pinned ? '◆ ' : '') + noteName(note);
      row.classList.toggle('selected', note === active);
      row.setAttribute('aria-pressed',note === active);
      list.append(row);
    }
    if (!ordered.length) list.textContent = filter ? 'Ничего не найдено' : 'Пока нет заметок';
  }
  function select(note) {
    active = note;
    editor.hidden = !note;
    title.value = note?.title || '';
    text.value = note?.text || '';
    pin.textContent = note?.pinned ? 'Открепить' : 'Закрепить';
    pin.setAttribute('aria-pressed',!!note?.pinned);
    status.textContent = '';
    renderList();
  }
  function update() {
    if (!active) return;
    Object.assign(active,{title:title.value,text:text.value,updated:Date.now()});
    save();
    renderList();
  }
  title.oninput = text.oninput = update;
  search.oninput = renderList;
  $('#noteAdd').onclick = () => {
    const note = {id:crypto.randomUUID(),title:'',text:'',pinned:false,updated:Date.now()};
    notes.unshift(note);
    search.value = '';
    save();
    select(note);
    title.focus();
  };
  pin.onclick = () => {
    if (!active) return;
    active.pinned = !active.pinned;
    save();
    select(active);
  };
  $('#noteCopy').onclick = async () => {
    if (!active) return;
    try {
      await navigator.clipboard.writeText([active.title,active.text].filter(Boolean).join('\n'));
      status.textContent = 'Скопировано';
    } catch { status.textContent = 'Не удалось скопировать. Выделите текст и нажмите Ctrl+C.'; }
  };
  $('#noteRemove').onclick = () => {
    if (!active || !confirm('Удалить эту заметку?')) return;
    notes = notes.filter(n => n !== active);
    save();
    select(notes[0]);
  };
  $('#openNotes').onclick = () => {
    search.value = '';
    select(active || notes[0]);
    panel.showModal();
  };
}
