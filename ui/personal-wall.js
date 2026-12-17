'use strict';

function isPersonalWallpaper(id) {
  return typeof id === 'string' && (id === 'custom' || /^custom-[0-9a-f-]{36}$/.test(id));
}

function makePersonalWallpaper() {
  const picker = $('#wallFile'), trigger = $('#selectWallpaper'), status = $('#wallStatus');
  const menu = $('#wallContext');
  const removeDialog = $('#wallRemoveDialog'), shelf = $('#walls');
  const records = new Map();
  let database, selected, editing;

  function openDatabase() {
    if (!database) {
      database = new Promise((resolve,reject) => {
        const opening = indexedDB.open('ailo-wallpaper',1);
        opening.onupgradeneeded = () => opening.result.createObjectStore('images');
        opening.onsuccess = () => resolve(opening.result);
        opening.onerror = () => reject(opening.error);
      }).catch(error => { database = null; throw error; });
    }
    return database;
  }
  async function access(mode, run) {
    const db = await openDatabase();
    return new Promise((resolve,reject) => {
      const tx = db.transaction('images',mode);
      const result = run(tx.objectStore('images'));
      tx.oncomplete = () => resolve(result.map(r=>r.result));
      tx.onerror = tx.onabort = () => reject(tx.error);
    });
  }
  function showMessage(message) {
    status.textContent = message;
    status.hidden = !message;
  }
  function hideMenu() {
    if (menu.matches(':popover-open')) menu.hidePopover();
  }
  function openMenu(event, tile, record) {
    event.preventDefault();
    selected = record;
    menu.showPopover();
    const rect = tile.getBoundingClientRect();
    const x = event.clientX || rect.right;
    const y = event.clientY || rect.bottom;
    menu.style.left = Math.max(4,Math.min(x,innerWidth-menu.offsetWidth-5))+'px';
    menu.style.top = Math.max(4,Math.min(y,innerHeight-menu.offsetHeight-5))+'px';
    $('#renameWallpaper').focus({preventScroll:true});
  }
  function addImage(value) {
    const record = {...value,url:URL.createObjectURL(value.image)};
    const tile = button(record.name,'<i></i><span></span>',()=>apply({wallpaper:record.id}));
    tile.dataset.wall = record.id;
    tile.setAttribute('aria-pressed',prefs.wallpaper === record.id);
    tile.firstChild.style.setProperty('--thumb','url("'+record.url+'")');
    tile.lastChild.textContent = record.name;
    tile.oncontextmenu = e => openMenu(e,tile,record);
    tile.onkeydown = e => {
      if (e.key === 'ContextMenu' || (e.shiftKey && e.key === 'F10')) openMenu(e,tile,record);
    };
    const card = document.createElement('div');
    card.className = 'wallCard';
    card.append(tile);
    shelf.append(card);
    records.set(record.id,{record,tile,card});
  }
  async function use(file) {
    if (!file || file.size > 25*1024*1024) throw Error('Размер изображения должен быть меньше 25 МБ.');
    if (!/^image\/(png|jpeg|webp|bmp|gif)$/.test(file.type)) throw Error('Выберите PNG, JPEG, WebP, BMP или GIF.');
    const image = await createImageBitmap(file);
    try {
      const scale = Math.min(1,2560/Math.max(image.width,image.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.max(1,Math.round(image.width*scale));
      canvas.height = Math.max(1,Math.round(image.height*scale));
      canvas.getContext('2d').drawImage(image,0,0,canvas.width,canvas.height);
      const blob = await new Promise(resolve=>canvas.toBlob(resolve,'image/webp',.9));
      if (!blob) throw Error('Не удалось обработать изображение.');
      const id = 'custom-'+crypto.randomUUID();
      const value = {id,name:file.name.replace(/\.[^.]+$/,'').trim().slice(0,40) || 'Мои обои',image:blob};
      await access('readwrite',store=>[store.put(value,id)]);
      addImage(value);
      apply({wallpaper:id});
      return id;
    } finally { image.close(); }
  }

  trigger.onclick = () => { picker.value = ''; picker.click(); };
  picker.onchange = async () => {
    const file = picker.files[0];
    if (!file) return;
    trigger.disabled = true;
    showMessage('Сохраняем обои…');
    try { await use(file); showMessage('Обои сохранены.'); }
    catch (error) { showMessage(error.message || 'Не удалось сохранить обои.'); }
    finally { trigger.disabled = false; }
  };
  document.addEventListener('pointerdown', e => { if (!menu.contains(e.target)) hideMenu(); });
  document.addEventListener('keydown', e => { if (e.key === 'Escape') hideMenu(); });
  $('#appearance').addEventListener('beforetoggle',e=>{
    if (e.newState === 'closed') { hideMenu(); finishRename(false); }
  });
  function returnToGallery() {
    if (state.mode === 'home' && !$('#appearance').matches(':popover-open')) $('#appearance').showPopover();
  }
  removeDialog.onclose = returnToGallery;
  function finishRename(focus) {
    if (!editing) return;
    const {item,form} = editing;
    editing = null;
    form.remove();
    item.card.classList.remove('renaming');
    if (focus) item.tile.focus({preventScroll:true});
  }
  $('#renameWallpaper').onclick = () => {
    hideMenu();
    if (!selected) return;
    finishRename(false);
    const item = records.get(selected.id);
    const form = document.createElement('form');
    form.className = 'wallRenameInline';
    const name = document.createElement('input');
    name.type = 'text';
    name.maxLength = 40;
    name.required = true;
    name.value = item.record.name;
    name.setAttribute('aria-label','Название обоев');
    const save = button('Сохранить имя',icon('check'));
    save.type = 'submit';
    form.append(name,save);
    form.onkeydown = e => {
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); finishRename(true); }
    };
    form.onsubmit = async e => {
      e.preventDefault();
      const value = name.value.trim();
      if (!value || save.disabled) return;
      save.disabled = true;
      const key = item.record.id === 'custom' ? 'current' : item.record.id;
      try {
        await access('readwrite',store=>[store.put({id:item.record.id,name:value,image:item.record.image},key)]);
        item.record.name = value;
        item.tile.lastChild.textContent = value;
        item.tile.setAttribute('aria-label',value);
        if (editing?.form === form) finishRename(true);
      } catch {
        save.disabled = false;
        showMessage('Не удалось переименовать обои.');
      }
    };
    editing = {form,item};
    item.card.classList.add('renaming');
    item.card.append(form);
    name.focus({preventScroll:true});
    name.select();
  };
  $('#deleteWallpaper').onclick = () => {
    hideMenu();
    if (!selected) return;
    $('#wallRemoveName').textContent = selected.name;
    removeDialog.showModal();
  };
  $('#cancelWallRemove').onclick = () => removeDialog.close();
  $('#confirmWallRemove').onclick = async () => {
    if (!selected) return;
    const item = records.get(selected.id);
    try {
      await access('readwrite',store=>[store.delete(item.record.id === 'custom' ? 'current' : item.record.id)]);
      records.delete(item.record.id);
      if (prefs.wallpaper === item.record.id) apply({wallpaper:defaults.wallpaper});
      if (editing?.item === item) finishRename(false);
      item.card.remove();
      setTimeout(()=>URL.revokeObjectURL(item.record.url),500);
      removeDialog.close();
      showMessage('Обои удалены.');
    } catch { removeDialog.close(); showMessage('Не удалось удалить обои.'); }
  };
  const ready = access('readonly',store=>[store.getAll(),store.getAllKeys()]).then(([values,keys]) => {
    values.forEach((value,i) => {
      if (value instanceof Blob && keys[i] === 'current') addImage({id:'custom',name:'Мои обои',image:value});
      else if (isPersonalWallpaper(value?.id) && value.image instanceof Blob) addImage(value);
    });
  }).catch(()=>showMessage('Не удалось загрузить сохранённые обои.')).then(()=>{
    if (isPersonalWallpaper(prefs.wallpaper)) apply({wallpaper:records.has(prefs.wallpaper) ? prefs.wallpaper : defaults.wallpaper});
  });
  return {use,ready,imageFor: id => records.has(id) ? 'url("'+records.get(id).record.url+'")' : ''};
}
