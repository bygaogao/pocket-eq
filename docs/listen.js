/* Client-side only. Files come from a user gesture and never leave this page. */
(() => {
  'use strict';
  const get = id => document.getElementById(id);
  const all = selector => Array.from(document.querySelectorAll(selector));
  const zh = document.documentElement.lang.startsWith('zh');
  const t = (cn,en) => zh ? cn : en;
  const root=get('listen'), media=get('audio'), play=get('play'), deck=get('deck');
  const previous=get('previous'), volume=get('volume'), mute=get('mute');
  const presetFile=get('preset-file'), local=get('local'), skip=get('seek');
  const demo=media.getAttribute('src');
  const modeButtons=all('[data-mode]');
  const names=modeButtons.map(button=>button.querySelector('span').textContent);
  const defaults=tunings.map((p,i)=>({...p,title:names[i]}));
  const handoff=document.querySelector('meta[name="tonedeck-presets"]');
  if (handoff) {
    // Editor previews use generic roles. A listening set can include separate
    // UTF-8 display labels deliberately entered for that file.
    const captions=document.querySelector('meta[name="tonedeck-labels"]');
    const labels=captions?captions.content.split(',').map(token=>
      new TextDecoder().decode(Uint8Array.from(atob(token),c=>c.charCodeAt(0)))):
      zh?['草稿','原稿','对照']:['Draft','Original','Reference'];
    const sides=captions?['SIDE 1','SIDE 2','SIDE 3']:['DRAFT','ORIGINAL','REFERENCE'];
    const entries=handoff.content.split(',').map((data,i)=>data ? {
      ...TonePeq.parse(atob(data)),title:labels[i],name:sides[i],named:!!captions
    } : null).filter(Boolean);
    for (let i=0;i<3;i++) {
      defaults[i]=entries[i]||defaults[3];
      modeButtons[i].hidden=!entries[i];
    }
    defaults[3]={...defaults[3],title:t('原声','Flat')};
    root.querySelector('.presets').style.setProperty('--slots',entries.length+1);
    get('restore-preset').setAttribute('aria-label',t('恢复此档参数','Restore this preset'));
    get('restore-preset').title=t('恢复此档参数','Restore this preset');
  }
  const slots=defaults.slice();
  function analyzeBank(rate) {
    const bank=slots.map(profile=>TonePeq.analyze(profile,rate));
    if (handoff) {
      // A new, flat draft must null against Flat. Keep a fixed reference
      // derived from the initial draft, even while the user edits its gain.
      const initial=slots[0]===defaults[0]?bank[0]:TonePeq.analyze(defaults[0],rate);
      const gain=Math.min(-1,initial.profile.gain+initial.pad);
      slots[3]={...defaults[3],gain};
      bank[3]=TonePeq.analyze(slots[3],rate);
    }
    return bank;
  }
  const reduced=window.matchMedia('(prefers-reduced-motion: reduce)');
  const signed=(n,digits=1) => {
    const rounded=Number(n.toFixed(digits));
    return (rounded<0?'−':rounded>0?'+':'')+Math.abs(rounded).toFixed(digits);
  };
  const chart=new ToneChart(get('chart'),model=>{
    const preset=model.profile;
    const count=preset.bands.length;
    return preset.title+' · '+t('前级 ','Preamp ')+signed(preset.gain)+' dB · '+
      t('估算全频峰值 ','Estimated full-band peak ')+signed(model.fullPeak)+' dB · '+
      (count?preset.bands.map(([hz,gain,q,kind])=>(kind||'PK')+' '+hz+' Hz '+signed(gain,2)+' dB Q '+q).join(', '):t('无滤波','No filters'));
  },signed);

  let selected=0, last=handoff && !modeButtons[1].hidden ? 1 : 3, readId=0, playId=0;
  let models=analyzeBank(48000);
  let context, source, bank, localUrl='', beforeMute=35;
  let raf=0, lastPaint=0;
  let playing=false, starting=false;
  const fine=new ToneFineView(root,t,signed,()=>{
    readId++;
    return {slot:selected,profile:slots[selected]};
  },profile=>{
    if (profile===slots[selected]) present();
    else replace(selected,profile,true);
  });
  chart.pick=index=>fine.pick(index);
  const blind=new ToneTrialView(root,t,()=>{
    readId++;
    fine.cancel();
    return {a:selected,b:last,labels:[slots[selected].title,slots[last].title]};
  },session=>{
    if (session) {
      if (session.match) bank?.match(session.pair.A,session.pair.B);
      else bank?.match();
      bank?.select(session.active);
      drawTrack();
    } else {
      bank?.match();
      bank?.select(selected);
      present();
    }
  },()=>playing && !starting && !media.paused && !media.seeking && media.readyState>=3 &&
    context?.state==='running' && volume.valueAsNumber>0 ? context.currentTime : null);

  function info(id,message='',error=false) {
    const box=get(id);
    box.classList.toggle('error',error);
    box.hidden=!message;
    box.textContent=message;
  }

  function present() {
    if (blind.session) { blind.display(); return; }
    const model=models[selected], preset=model.profile;
    const flat=selected===3, count=preset.bands.length;
    root.dataset.setting=String(selected);
    get('mode-id').textContent=flat ? t('参考','REF') : (handoff ? 'PEQ 0' : 'EQ 0')+(selected+1);
    get('band-count').textContent=flat?t('无滤波','Unfiltered'):count+t(' 段',count===1?' band':' bands');
    get('side').textContent=flat?'00':'0'+(selected+1);
    get('label-mode').textContent=preset.custom?'CUSTOM':flat?'FLAT':preset.name.toUpperCase();
    const title=get('mode-name');
    title.textContent=preset.title;
    title.title=preset.title;
    const compact=!!preset.custom || (!!preset.named && Array.from(preset.title).length>4);
    title.classList.toggle('custom',compact);
    get('preamp').textContent=t('前级 ','Preamp ')+signed(preset.gain,Math.abs(preset.gain*10%1)>.000001?2:1)+' dB';
    get('rate').textContent=(model.rate/1000)+' kHz';
    get('load-preset').hidden=flat || fine.active;
    get('restore-preset').hidden=!preset.custom || fine.active;
    const previousTitle=slots[last].title;
    const cue=previous.querySelector('span');
    cue.textContent=previousTitle;
    cue.dataset.verb=t('对比','Compare ');
    previous.setAttribute('aria-label',cue.dataset.verb+previousTitle);
    previous.title=t('切回','Switch back to ')+previousTitle+' · Backspace';
    modeButtons.forEach((button,i)=>{
      button.setAttribute('aria-pressed',String(i===selected));
      button.querySelector('span').textContent=slots[i].title;
      button.title=slots[i].title;
    });
    const pad=get('pad');
    pad.hidden=model.pad>=-.00001;
    pad.textContent=t('试听补偿 ','Trim ')+signed(model.pad)+' dB';
    pad.title=t('按全频峰值估算，仅在试听时衰减，文件不变','Trim based on the full-band peak. Only playback changes.');
    info('preset-status');
    const comparison=fine.draw(selected,model);
    chart.set(model,comparison,fine.index);
    drawTrack();
  }

  function choose(index) {
    if (index===selected || !Number.isInteger(index) || index<0 || index>=slots.length) return;
    if (blind.session || fine.active || modeButtons[index].hidden) return;
    fine.cancel();
    bank?.select(index);
    last=selected;
    selected=index;
    readId++;
    present();
  }

  function replace(slot,preset,edit=false) {
    const apply=()=>{
      const model=TonePeq.analyze(preset,context?.sampleRate||48000);
      bank?.replace(slot,model);
      models[slot]=model;
      slots[slot]=preset;
      present();
    };
    if (edit) apply();
    else {
      info('preset-status');
      fine.replace(slot,apply);
    }
  }

  const errors={
    size:t('请选择不超过 32 KB 的 TXT。','Choose a TXT file up to 32 KB.'),
    format:t('请选择带前级和 PK、LSC 或 HSC 频段的 PEQ TXT。','Choose PEQ text with a preamp and PK, LSC or HSC filters.'),
    preamp:t('前级范围为 −30 到 +12 dB。','Preamp range is −30 to +12 dB.'),
    duplicate:t('频段编号重复，请检查原文件。','Duplicate filter number. Check the TXT file.'),
    bounds:t('请检查频率、增益和 Q 值范围。','Check the frequency, gain and Q ranges.'),
    empty:t('需要前级和至少一个启用的频段。','Include a preamp and at least one active band.')
  };

  async function loadPreset(file) {
    if (!file || selected===3 || blind.session) return;
    if (fine.active) {
      info('preset-status',t('请先完成微调。','Choose Done before loading a new file.'),true);
      return;
    }
    fine.cancel();
    const slot=selected, ticket=++readId;
    info('preset-status',t('正在读取参数…','Reading preset…'));
    try {
      if (file.size>32768) throw new RangeError('size');
      if (!/\.txt$/i.test(file.name)) throw new RangeError('format');
      const buffer=await file.arrayBuffer();
      if (ticket!==readId) return;
      const bom=new Uint8Array(buffer,0,Math.min(2,buffer.byteLength));
      const encoding=bom[0]===255 && bom[1]===254?'utf-16le':bom[0]===254 && bom[1]===255?'utf-16be':'utf-8';
      const text=new TextDecoder(encoding,{fatal:true}).decode(buffer);
      const title=file.name.slice(0,-4).replace(/^(?:音色盘-|ToneDeck-)/,'').trim() || t('我的预设','My preset');
      replace(slot,{...TonePeq.parse(text),custom:true,title});
    } catch (error) {
      if (ticket!==readId) return;
      info('preset-status',errors[error.message]||t('无法读取这份预设，请换一个 TXT。','Couldn’t load this preset. Try another TXT.'),true);
    }
  }

  modeButtons.forEach((button,index)=>button.addEventListener('click',()=>choose(index)));
  previous.addEventListener('click',()=>choose(last));
  presetFile.addEventListener('change',()=>{
    const file=presetFile.files[0];
    presetFile.value='';
    loadPreset(file);
  });
  get('restore-preset').addEventListener('click',()=>{
    readId++;
    replace(selected,defaults[selected]);
    if (!fine.pending) presetFile.focus();
  });

  function enableAudio() {
    if (bank) return;
    const Engine=window.AudioContext||window.webkitAudioContext;
    if (!Engine) throw new Error('engine');
    if (!context) {
      try { context=new Engine({sampleRate:48000}); }
      catch { context=new Engine(); }
      context.addEventListener('statechange',()=>blind.heard());
    }
    const rate=context.sampleRate;
    if (!context.createIIRFilter || !context.createMediaElementSource) throw new Error('engine');
    if (rate<=40000) throw new RangeError('rate');
    if (models[0].rate!==rate) models=analyzeBank(rate);
    if (!source) source=context.createMediaElementSource(media);
    bank=new ToneBank(context,source,context.destination,models,blind.session?.active??selected,volume.valueAsNumber/100);
    present();
  }

  function setStarting(value) {
    starting=value;
    play.setAttribute('aria-busy',String(value));
  }

  function setPlaying(value) {
    setStarting(false);
    playing=value;
    blind.heard();
    for (const button of [deck,play]) {
      button.setAttribute('aria-pressed',String(value));
      button.setAttribute('aria-label',value?t('暂停','Pause'):t('播放','Play'));
    }
    cancelAnimationFrame(raf);
    if (value && !reduced.matches) raf=requestAnimationFrame(advance);
    drawTrack();
  }

  function playbackError(reason) {
    media.pause();
    setPlaying(false);
    const message=reason==='engine'
      ?t('此浏览器缺少所需的 Web Audio 功能。请用新版 Edge 或 Chrome 打开。','This browser lacks the required Web Audio features. Try a recent Edge or Chrome version.')
      :reason==='rate'?t('当前采样率过低，请改用 44.1 或 48 kHz。','Sample rate too low. Try 44.1 or 48 kHz.')
      :localUrl?t('文件无法播放。请换一个 MP3、WAV 文件，或换回示例。','Unsupported audio. Try an MP3 or WAV file, or go back to the demo.')
      :t('无法播放示例。请检查声音权限，或选择本地音频。','Couldn’t play the demo. Check sound permissions or choose local audio.');
    info('load-status',message,true);
  }

  function stop() {
    playId++;
    media.pause();
    setPlaying(false);
  }

  async function toggle() {
    if (starting || !media.paused) { stop(); return; }
    const ticket=++playId;
    try {
      setStarting(true);
      info('load-status');
      enableAudio();
      if (media.error) media.load();
      const resume=context.resume();
      const start=media.play();
      await Promise.all([resume,start]);
      if (ticket===playId && !media.paused) setPlaying(true);
    } catch (error) {
      if (ticket===playId) playbackError(error.message);
    }
  }

  function changeTrack(file) {
    stop();
    blind.exit();
    segment.reset();
    info('load-status');
    const old=localUrl;
    localUrl=file?URL.createObjectURL(file):'';
    localWave.track(file);
    get('reset').hidden=!file;
    get('track').textContent=file?file.name:'Three Takes';
    get('track').title=get('track').textContent;
    media.src=localUrl||demo;
    media.load();
    if (old) URL.revokeObjectURL(old);
    drawTrack();
  }

  function adjust(value) {
    volume.value=value;
    volume.style.setProperty('--level',value+'%');
    volume.setAttribute('aria-valuetext',value+'%');
    volume.title=value+'%';
    mute.setAttribute('aria-pressed',String(!value));
    mute.setAttribute('aria-label',value?t('静音','Mute'):t('取消静音','Unmute'));
    mute.querySelector('use').setAttribute('href',value?'#volume-on':'#volume-off');
    bank?.setVolume(value/100);
    blind.heard();
    if (value) beforeMute=value;
  }

  volume.addEventListener('input',()=>adjust(volume.valueAsNumber));
  mute.addEventListener('click',()=>adjust(volume.valueAsNumber?0:beforeMute));
  play.addEventListener('click',toggle);
  deck.addEventListener('click',toggle);
  local.addEventListener('change',()=>{
    const file=local.files[0];
    local.value='';
    if (file) changeTrack(file);
  });
  get('reset').addEventListener('click',()=>changeTrack(null));
  media.addEventListener('error',()=>{ if (media.error) playbackError(); });
  media.addEventListener('playing',()=>{ if (!media.paused) setPlaying(true); });
  media.addEventListener('pause',()=>{ if (media.paused) setPlaying(false); });
  media.addEventListener('waiting',()=>{ if (!media.paused) setStarting(true); blind.heard(); });
  for (const event of ['seeking','seeked','canplay']) media.addEventListener(event,()=>blind.heard());
  media.addEventListener('timeupdate',drawTrack);
  const localWave=new LocalWave(drawTrack);
  for (const event of ['loadedmetadata','durationchange']) media.addEventListener(event,()=>{
    if (localUrl && localUrl===media.currentSrc && media.readyState>=1) localWave.prepare(media.duration);
    drawTrack();
  });
  skip.addEventListener('input',()=>{
    if (media.readyState>0 && Number.isFinite(media.duration)) {
      media.currentTime=segment.clamp(skip.valueAsNumber);
      drawTrack();
    }
  });

  const stamp=n=>Math.floor(n/60)+':'+String(Math.floor(n%60)).padStart(2,'0');
  const segment=new ToneSegment(media,get('loop'),stamp,t,message=>{
    info('load-status',message,!!message);
    drawTrack();
  });
  const wave=get('wave');
  const pen=wave.getContext('2d');
  function drawTrack() {
    const duration=Number.isFinite(media.duration) && media.duration>0?media.duration:localUrl?0:24;
    const now=Math.max(0,Math.min(duration,media.currentTime||0));
    const fraction=duration ? now/duration : 0;
    const label=stamp(now)+' / '+stamp(duration);
    if (get('clock').textContent!==label) get('clock').textContent=label;
    skip.max=duration||1;
    skip.value=now;
    skip.disabled=!duration || media.readyState===0;
    get('loop').disabled=!Number.isFinite(media.duration) || media.duration<.5 || !!media.error;
    skip.setAttribute('aria-valuetext',label);
    // The stylus follows the record from the lead-in towards the label.
    deck.style.setProperty('--arm',(24+21*fraction).toFixed(2)+'deg');
    const values=localUrl?localWave.samples:levels;
    const kind=localUrl?(values?'file':'progress'):'demo';
    if (wave.dataset.source!==kind) wave.dataset.source=kind;
    if (!pen) return;
    const width=wave.clientWidth, height=wave.clientHeight;
    const dpi=Math.max(1,Math.min(3,window.devicePixelRatio||1));
    if (!width || !height) return;
    const w=Math.round(width*dpi),h=Math.round(height*dpi);
    if (wave.width!==w || wave.height!==h) { wave.width=w; wave.height=h; }
    pen.setTransform(w/width,0,0,h/height,0,0);
    pen.clearRect(0,0,width,height);
    const count=Math.max(25,Math.floor(width/4));
    const color=getComputedStyle(root).getPropertyValue('--tint').trim();
    if (!values) {
      // Seeking remains available during decoding and for long recordings.
      pen.fillStyle='#cdc2b1';
      pen.fillRect(0,height*.5-1.5,width,3);
      pen.fillStyle=color;
      pen.fillRect(0,height*.5-1.5,width*fraction,3);
    } else {
      for (let i=0;i<count;i++) {
        const amp=values[Math.floor(i/count*values.length)]/100;
        const bar=Math.max(3,amp*(height-2));
        pen.fillStyle=i/count<=fraction?color:'#b3a999';
        pen.fillRect(i*width/count,(height-bar)/2,2.4,bar);
      }
    }
    segment.draw(pen,width,height,duration,color);
    pen.fillStyle=color;
    pen.fillRect(Math.round(fraction*(width-2)),0,2,height);
  }
  function advance(now) {
    if (!playing || reduced.matches) return;
    if (now-lastPaint>=45) {
      drawTrack();
      lastPaint=now;
    }
    raf=requestAnimationFrame(advance);
  }
  reduced.addEventListener?.('change',()=>setPlaying(!media.paused));
  window.addEventListener('resize',drawTrack);
  window.addEventListener('pagehide',event=>{
    stop();
    if (event.persisted) return;
    localWave.track(null);
    if (localUrl) URL.revokeObjectURL(localUrl);
    bank?.dispose();
    if (context && context.state!=='closed') context.close();
  });

  root.addEventListener('dragover',event=>{
    if (!event.dataTransfer.types.includes('Files')) return;
    event.preventDefault();
    event.dataTransfer.dropEffect='copy';
    root.classList.add('dragging');
  });
  root.addEventListener('dragleave',e=>{
    if (!root.contains(e.relatedTarget)) root.classList.remove('dragging');
  });
  root.addEventListener('drop',event=>{
    event.preventDefault();
    root.classList.remove('dragging');
    if (blind.session) {
      info('load-status',t('请先退出盲听。','Exit the test first.'),true);
      return;
    }
    const files=event.dataTransfer.files;
    if (files.length!==1) {
      info('load-status',t('请一次放入一个文件。','Drop one file at a time.'),true);
      return;
    }
    const file=files[0];
    if (/\.txt$/i.test(file.name)) {
      if (selected===3) info('preset-status',t('先选一个 EQ 档位。','Choose an EQ slot first.'),true);
      else loadPreset(file);
    } else if (file.type.startsWith('audio/') || /\.(wav|mp3|m4a|flac|ogg|aac|opus)$/i.test(file.name)) changeTrack(file);
    else info('load-status',t('请选择音频或 PEQ TXT。','Choose an audio file or PEQ TXT.'),true);
  });
  const dialog=get('lightbox');
  // Respond only to an explicit paste into the player. Ordinary clipboard
  // contents, text fields and the rest of the site are left alone.
  document.addEventListener('paste',event=>{
    if (blind.session || dialog?.open || root.getBoundingClientRect().bottom<0 ||
        (event.target!==document.body && !root.contains(event.target)) ||
        event.target.isContentEditable || event.target.matches('textarea,input[type=text]')) return;
    const text=event.clipboardData?.getData('text/plain');
    if (!text || !/^\s*(?:Preamp\s*:|Filter\s+\d+\s*:)/im.test(text.slice(0,32768))) return;
    event.preventDefault();
    if (selected===3) info('preset-status',t('先选一个 EQ 档位。','Choose an EQ slot first.'),true);
    else loadPreset(new File([text],t('粘贴的参数.txt','Pasted preset.txt'),{type:'text/plain'}));
  });
  document.addEventListener('keydown',event=>{
    const target=event.target;
    if (dialog?.open || get('sections')?.classList.contains('open')) return;
    if (fine.shortcut(event)) {
      event.preventDefault();
      return;
    }
    if (event.key==='Escape' && blind.session) {
      blind.exit();
      event.preventDefault();
      return;
    }
    if (event.key==='Escape' && segment.a!==null && (root.contains(target)||target===document.body)) {
      segment.reset();
      event.preventDefault();
      return;
    }
    if (event.repeat || event.ctrlKey || event.altKey || event.metaKey ||
        event.shiftKey || event.isComposing || target.isContentEditable ||
        target.matches('input:not([type=file]),textarea,select') || root.getBoundingClientRect().bottom<0) return;
    if (target!==document.body && !root.contains(target)) return;
    if (blind.session && /^[abx]$/i.test(event.key)) blind.listen(event.key.toUpperCase());
    else if (/^[0123]$/.test(event.key)) choose(event.key==='0'?3:Number(event.key)-1);
    else if (event.key==='Backspace') choose(last);
    else if (event.code==='Space' && target===document.body) toggle();
    else return;
    event.preventDefault();
  });

  adjust(volume.valueAsNumber);
  present();
  if (!dialog) return;

  const menu=get('menu'),nav=get('sections');
  function showMenu(open,focus=false) {
    menu.setAttribute('aria-expanded',String(open));
    menu.querySelector('use').setAttribute('href',open?'#close':'#menu-icon');
    nav.classList.toggle('open',open);
    if (focus) (open?nav.querySelector('a'):menu).focus();
  }
  menu.addEventListener('click',()=>showMenu(menu.getAttribute('aria-expanded')!=='true',true));
  document.addEventListener('click',e=>{
    if (nav.classList.contains('open') && !menu.contains(e.target)) showMenu(false);
  });
  document.addEventListener('focusin',e=>{
    if (nav.classList.contains('open') && !menu.contains(e.target) && !nav.contains(e.target)) showMenu(false);
  });
  document.addEventListener('keydown',event=>{
    if (event.key==='Escape' && nav.classList.contains('open')) showMenu(false,true);
  });

  function choices(selector,change) {
    const buttons=all(selector);
    buttons.forEach(button=>button.addEventListener('click',()=>{
      buttons.forEach(b=>b.setAttribute('aria-pressed',String(b===button)));
      change(button);
    }));
  }
  choices('[data-shot]',button=>{
    const screen=get('screen');
    const path=button.dataset.shot;
    screen.src=path;
    screen.alt='ToneDeck · '+button.textContent;
    screen.classList.toggle('compact',/\/mini-/.test(path));
  });
  choices('[data-preset]',button=>{
    const path='examples/'+button.dataset.preset;
    const image=path+(zh?'-zh':'')+'.png';
    get('card-preview').src=image;
    get('card-preview').alt=button.textContent+t('预设曲线和参数二维码',' EQ curve and QR code');
    get('card').href=image;
    get('txt').href=path+'.txt';
  });
  for (const [button,source] of [['preview','screen'],['expand-card','card-preview']]) {
    get(button).addEventListener('click',()=>{
      const image=get(source);
      get('large-preview').src=image.src;
      get('large-preview').alt=image.alt;
      dialog.showModal();
    });
  }
  get('dismiss').addEventListener('click',()=>dialog.close());
  dialog.addEventListener('click',event=>{ if (event.target===dialog) dialog.close(); });
  const sections=all('.top nav a');
  if ('IntersectionObserver' in window) {
    const observer=new IntersectionObserver(entries=>{
      const current=entries.find(entry=>entry.isIntersecting);
      if (!current) return;
      sections.forEach(a=>{
        if (a.hash==='#'+current.target.id) a.setAttribute('aria-current','location');
        else a.removeAttribute('aria-current');
      });
    },{rootMargin:'-18% 0px -46% 0px'});
    sections.forEach(a=>observer.observe(get(a.hash.slice(1))));
  }
})();
