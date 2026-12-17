'use strict';

function makeVoiceSearch() {
  const address = $('#address');
  const controls = new Map([
    [query,{button:$('#voiceSearch'),status:$('#voiceStatus'),label:'Диктовать в поиске'}],
    [address,{button:$('#voiceAddress'),status:$('#addressVoiceStatus'),label:'Диктовать в адресной строке'}]
  ]);
  const consent = $('#voiceConsentDialog'), deviceDialog = $('#voiceDeviceDialog');
  const select = $('#voiceDeviceSelect'), language = $('#voiceLanguageSelect'), save = $('#voiceDeviceSave');
  let serial = 0, session = null, pending;

  function update(field, phase, detail = '') {
    for (const [target,control] of controls) {
      const current = target === field;
      const recording = current && phase === 'recording';
      control.button.classList.toggle('recording',recording);
      control.button.setAttribute('aria-pressed',recording);
      control.button.setAttribute('aria-label',recording ? 'Остановить запись' : control.label);
      control.button.innerHTML = icon(recording ? 'stopSquare' : 'mic');
      control.button.disabled = phase !== 'idle' && !recording;
      control.status.textContent = current ? detail : '';
      control.status.classList.toggle('recording',recording);
      control.status.hidden = !current || !detail;
    }
    layout();
  }
  function deviceMessage(text = '') {
    $('#voiceDeviceStatus').textContent = text;
    $('#voiceDeviceStatus').hidden = !text;
  }
  function stopTracks(item) {
    clearTimeout(item.timer);
    item.stream?.getTracks().forEach(track=>track.stop());
    item.stream = null;
  }
  function cancel(close = true) {
    const item = session;
    if (!item) {
      if ([...controls.values()].some(control=>!control.status.hidden)) update(null,'idle');
      return;
    }
    session = null;
    send('voiceCancel',{id:item.id});
    if (item.recorder && item.recorder.state !== 'inactive') item.recorder.stop();
    stopTracks(item);
    if (close && deviceDialog.open) deviceDialog.close();
    update(null,'idle');
  }
  function fail(item,error) {
    if (session !== item) return;
    const message = error?.name === 'NotAllowedError' ? 'Доступ к микрофону запрещён. Проверьте разрешения AILO и Windows.' :
      error?.name === 'NotFoundError' || error?.name === 'OverconstrainedError' ?
        'Выбранный микрофон недоступен. Подключите его или выберите другой в настройках.' :
        error?.message || 'Микрофон недоступен. Проверьте подключение.';
    cancel(!item.choosing);
    if (item.choosing) deviceMessage(message);
    else update(item.field,'idle',message);
  }
  function arm(item,ms) {
    clearTimeout(item.timer);
    item.timer = setTimeout(()=>fail(item,Error('Микрофон не ответил. Проверьте его подключение.')),ms);
  }
  function begin(field,choose) {
    const item = {id:++serial, field, choosing:choose, language:prefs.voiceLanguage, chunks:[]};
    session = item;
    if (choose) {
      select.replaceChildren(new Option('Загрузка…',''));
      select.disabled = save.disabled = true;
      language.value = prefs.voiceLanguage;
      deviceMessage('Проверяем доступные микрофоны…');
      deviceDialog.showModal();
    } else field.focus({preventScroll:true});
    hideSuggestions();
    update(field,'preparing',choose ? '' : 'Подключаем микрофон…');
    send('voicePrepare',{id:item.id});
    arm(item,8000);
  }
  function request(field,choose) {
    if (prefs.blockMicrophone || prefs.voiceConsent === 'deny') {
      const error = 'Доступ к микрофону запрещён. Измените разрешение в настройках конфиденциальности.';
      if (field) update(field,'idle',error);
      else $('#voiceSettingsSummary').textContent = error;
      return;
    }
    if (!navigator.mediaDevices?.getUserMedia || !window.MediaRecorder) {
      if (field) update(field,'idle','Запись с микрофона недоступна в этой версии WebView2.');
      else $('#voiceSettingsSummary').textContent = 'Микрофон недоступен в этой версии WebView2.';
      return;
    }
    if (prefs.voiceConsent === 'ask') {
      pending = {field};
      consent.showModal();
    } else begin(field,choose || prefs.voiceDevice === null);
  }
  for (const [field,{button}] of controls) {
    button.onpointerdown = e => e.preventDefault();
    button.onclick = () => {
      if (session?.field === field && session.recorder?.state === 'recording') session.recorder.stop();
      else if (!session) request(field,false);
    };
  }
  $('#manageVoiceDevice').onclick = () => request(null,true);
  $('#voiceAllow').onclick = () => {
    const target = pending;
    pending = null;
    consent.close();
    apply({voiceConsent:'allow'});
    if (target) begin(target.field,true);
  };
  $('#voiceDeny').onclick = () => {
    const target = pending;
    pending = null;
    consent.close();
    apply({voiceConsent:'deny'});
    if (target?.field) update(target.field,'idle','Доступ к микрофону запрещён.');
  };
  $('#voiceDeviceCancel').onclick = () => deviceDialog.close();
  deviceDialog.onclose = () => { if (session?.choosing) cancel(false); };
  save.onclick = () => {
    const item = session;
    if (!item?.choosing || select.disabled) return;
    const option = select.selectedOptions[0];
    apply({voiceDevice:option.value,voiceDeviceName:option.textContent,voiceLanguage:language.value});
    item.choosing = false;
    item.language = prefs.voiceLanguage;
    deviceDialog.close();
    if (item.field) capture(item);
    else cancel(false);
  };

  async function encode(blob) {
    const context = new AudioContext();
    try {
      const decoded = await context.decodeAudioData(await blob.arrayBuffer());
      const offline = new OfflineAudioContext(1,Math.max(1,Math.min(384000,Math.floor(decoded.duration*16000))),16000);
      const source = offline.createBufferSource();
      source.buffer = decoded;
      source.connect(offline.destination);
      source.start();
      const samples = (await offline.startRendering()).getChannelData(0);
      const data = new Uint8Array(samples.length*2);
      const pcm = new DataView(data.buffer);
      for (let i=0;i<samples.length;i++) {
        const sample = Math.max(-1,Math.min(1,samples[i]));
        pcm.setInt16(i*2,sample<0 ? sample*32768 : sample*32767,true);
      }
      const blocks = [];
      for (let i=0;i<data.length;i+=16384) blocks.push(String.fromCharCode(...data.subarray(i,i+16384)));
      return btoa(blocks.join(''));
    } finally { await context.close(); }
  }

  async function capture(item) {
    item.field.focus({preventScroll:true});
    hideSuggestions();
    update(item.field,'preparing','Подключаем микрофон…');
    arm(item,12000);
    try {
      const audio = {channelCount:1,echoCancellation:true};
      if (prefs.voiceDevice) audio.deviceId = {exact:prefs.voiceDevice};
      const stream = await navigator.mediaDevices.getUserMedia({audio});
      if (session !== item) { stream.getTracks().forEach(track=>track.stop()); return; }
      clearTimeout(item.timer);
      item.stream = stream;
      item.recorder = new MediaRecorder(stream);
      item.recorder.ondataavailable = e => { if (e.data.size) item.chunks.push(e.data); };
      item.recorder.onerror = () => fail(item,Error('Запись прервана.'));
      item.recorder.onstop = async () => {
        stopTracks(item);
        if (session !== item) return;
        update(item.field,'processing','Распознаём речь…');
        try {
          const pcm = await encode(new Blob(item.chunks,{type:item.recorder.mimeType}));
          if (session === item) send('voiceAudio',{id:item.id,url:pcm,provider:item.language});
        } catch { fail(item,Error('Не удалось прочитать запись.')); }
      };
      item.recorder.start();
      item.timer = setTimeout(()=>{ if (item.recorder.state === 'recording') item.recorder.stop(); },23000);
      update(item.field,'recording', item.language === 'en' ? 'Запись · English' : 'Запись · Русский');
    } catch (error) { fail(item,error); }
  }

  async function ready(id) {
    const item = session;
    if (item?.id !== id) return;
    if (!item.choosing) { capture(item); return; }
    arm(item,12000);
    let probe;
    try {
      probe = await navigator.mediaDevices.getUserMedia({audio:true});
      if (session !== item) return;
      const devices = (await navigator.mediaDevices.enumerateDevices()).filter(d=>d.kind === 'audioinput' && d.deviceId);
      if (session !== item) return;
      clearTimeout(item.timer);
      select.replaceChildren(new Option('Системный по умолчанию',''));
      devices.filter(d=>d.deviceId !== 'default' && d.deviceId !== 'communications').forEach((device,i) =>
        select.add(new Option(device.label || 'Микрофон '+(i+1),device.deviceId)));
      select.value = [...select.options].some(o=>o.value === prefs.voiceDevice) ? prefs.voiceDevice : '';
      select.disabled = save.disabled = false;
      deviceMessage();
    } catch (error) { fail(item,error); }
    finally { probe?.getTracks().forEach(track=>track.stop()); }
  }

  return {
    ready, cancel,
    owns(field) { return session?.field === field; },
    result(data) {
      const item = session;
      if (item?.id !== data.voiceResult) return;
      if (item.choosing) { fail(item,Error(data.error)); return; }
      cancel();
      update(item.field,'idle',data.error);
      if (data.text && item.field) {
        item.field.value = data.text;
        item.field.focus({preventScroll:true});
        item.field.setSelectionRange(data.text.length,data.text.length);
        hideSuggestions();
      }
    },
    configure() {
      if (prefs.blockMicrophone || prefs.voiceConsent !== 'allow') cancel();
      $('#voicePolicy').value = prefs.voiceConsent;
      $('#voiceSettingsSummary').textContent =
        (prefs.voiceDeviceName || 'Системный по умолчанию') + ' · ' + (prefs.voiceLanguage === 'en' ? 'English' : 'Русский');
    }
  };
}

function renderSitePermissions(entries) {
  const container = $('#permissionItems');
  container.replaceChildren();
  if (!entries.length) { container.textContent = 'Сохранённых разрешений нет.'; return; }
  for (const entry of entries) {
    const row = document.createElement('label');
    row.className = 'row';
    const name = document.createElement('span');
    const origin = document.createElement('small');
    name.textContent = entry.kind === 'location' ? 'Геолокация' : 'Микрофон';
    origin.textContent = entry.origin;
    name.append(origin);
    const select = document.createElement('select');
    select.add(new Option('Разрешить','1'));
    select.add(new Option('Запретить','2'));
    select.add(new Option('Сбросить','0'));
    select.value = entry.allowed ? '1' : '2';
    select.onchange = () => send('permissionEdit',{id:Number(select.value),url:entry.id});
    row.append(name,select);
    container.append(row);
  }
}
