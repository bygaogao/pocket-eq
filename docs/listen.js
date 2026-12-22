/* Local Web Audio demo. No device permissions, requests for user files or analytics. */
(() => {
  'use strict';
  const get = id => document.getElementById(id);
  const all = selector => [...document.querySelectorAll(selector)];
  const zh = document.documentElement.lang.startsWith('zh');
  const localize = (en, cn) => zh ? cn : en;
  const modeButtons = all('[data-mode]');
  const play = get('play');
  const status = get('status');
  const skip = get('seek');
  const initialNote = status.textContent;
  const media = new Audio();
  media.preload = 'none';
  media.loop = true;
  media.playsInline = true;
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
  let audioContext;
  let mix = [];
  let selected = 0;
  let trackURL = '';
  let frame = 0;
  let previous = 0;
  let elapsed = 0;
  let last = 0;
  let switching = false;
  const two = n => String(n).padStart(2, '0');
  const stamp = n => Math.floor(n / 60) + ':' + two(Math.floor(n % 60));
  const duration = () => Number.isFinite(media.duration) && media.duration > 0
    ? media.duration : trackURL ? 0 : 24;

  function connect() {
    if (audioContext) return;
    const AudioEngine = window.AudioContext || window.webkitAudioContext;
    if (!AudioEngine) throw new Error('Web Audio');
    const context = new AudioEngine();
    const signal = context.createMediaElementSource(media);
    const master = context.createGain();
    master.gain.value = 0.48;
    master.connect(context.destination);
    // Running parallel signal paths preserves playback position and avoids frequency sweeps when switching.
    mix = tunings.map(({ bands, gain }, index) => {
      let node = signal;
      for (const [hz, db, q] of bands) {
        const filter = context.createBiquadFilter();
        filter.type = 'peaking';
        filter.frequency.value = hz;
        filter.gain.value = db;
        filter.Q.value = q;
        node.connect(filter);
        node = filter;
      }
      const weight = context.createGain();
      const trim = 10 ** (gain / 20);
      weight.gain.value = index === selected ? trim : 0;
      node.connect(weight);
      weight.connect(master);
      return { weight, trim };
    });
    audioContext = context;
  }

  function choose(index) {
    if (index < 0 || index >= tunings.length) return;
    selected = index;
    modeButtons.forEach((b, i) => b.setAttribute('aria-pressed', String(i === selected)));
    get('hint').textContent = modeButtons[index].dataset.summary;
    if (audioContext) {
      mix.forEach(({ weight, trim }, i) => {
        const now = audioContext.currentTime;
        weight.gain.cancelScheduledValues(now);
        weight.gain.setTargetAtTime(i === selected ? trim : 0, now, 0.014);
      });
    }
    drawField();
  }
  function info(message = initialNote, error = false) {
    status.textContent = message;
    status.toggleAttribute('data-error', error);
  }
  function setPlaying(active) {
    play.setAttribute('aria-pressed', String(active));
    play.setAttribute('aria-label', active ? localize('Pause','暂停') : localize('Play','播放'));
    cancelAnimationFrame(frame);
    last = 0;
    if (active) frame = requestAnimationFrame(update);
    drawTrack();
  }
  function playbackError() {
    setPlaying(false);
    info(trackURL
      ? localize('This file could not play. Try MP3, WAV or the demo.', '无法播放，请改用 MP3、WAV 或内置示例。')
      : localize('Audio unavailable. Check the browser sound permission and try again.', '无法播放，请检查浏览器声音权限后重试。'),true);
  }
  play.addEventListener('click', async () => {
    if (!media.paused) { media.pause(); return; }
    if (switching) return;
    switching = true;
    try {
      info();
      connect();
      if (!media.src) media.src = 'loop.mp3';
      const resume = audioContext.resume();
      const start = media.play();
      await Promise.all([resume, start]);
    } catch (err) {
      if (err.name !== 'AbortError') playbackError();
    } finally { switching = false; }
  });
  media.addEventListener('playing', () => setPlaying(true));
  media.addEventListener('pause', () => setPlaying(false));
  media.addEventListener('error', playbackError);
  media.addEventListener('loadedmetadata', drawTrack);
  media.addEventListener('timeupdate', drawTrack);
  skip.addEventListener('input', () => {
    if (media.readyState > 0) { media.currentTime = Number(skip.value); drawTrack(); }
  });
  function replaceTrack(file) {
    media.pause();
    info();
    if (trackURL) URL.revokeObjectURL(trackURL);
    trackURL = file ? URL.createObjectURL(file) : '';
    media.src = trackURL || 'loop.mp3';
    media.preload = 'metadata';
    media.load();
    get('reset').hidden = !trackURL;
    get('track').textContent = trackURL ? file.name : 'Three Takes';
    get('local').value = '';
    setPlaying(false);
  }
  get('local').addEventListener('change', e => {
    if (e.target.files.length) replaceTrack(e.target.files[0]);
  });
  get('reset').addEventListener('click', () => replaceTrack(null));
  window.addEventListener('pagehide', () => media.pause());

  // The central line shows the three peaking filters before their common level trim.
  function response(bands, x) {
    const rate = 48000;
    const angle = 2 * Math.PI * (20 * 1000 ** x) / rate;
    const power = (a,b,c) => (a + b*Math.cos(angle) + c*Math.cos(2*angle))**2
      + (b*Math.sin(angle) + c*Math.sin(2*angle))**2;
    let db = 0;
    for (const [f,g,q] of bands) {
      const w = 2*Math.PI*f/rate;
      const a = 10**(g/40);
      const z = Math.sin(w)/(2*q);
      const b = -2*Math.cos(w);
      db += 10*Math.log10(power(1+z*a,b,1-z*a) / power(1+z/a,b,1-z/a));
    }
    return db;
  }
  const lines = tunings.map(preset =>
    Array.from({length: 181}, (_,i) => response(preset.bands,i/180)));
  function surface(id) {
    const canvas = get(id);
    const {width:w,height:h} = canvas.getBoundingClientRect();
    if (!w || !h) return null;
    const scale = Math.min(2.5, window.devicePixelRatio || 1);
    const size = [Math.round(w*scale),Math.round(h*scale)];
    if (canvas.width !== size[0] || canvas.height !== size[1]) {
      [canvas.width,canvas.height] = size;
    }
    const ctx = canvas.getContext('2d');
    if (!ctx) return null;
    ctx.setTransform(scale,0,0,scale,0,0);
    ctx.clearRect(0,0,w,h);
    return {ctx,w,h};
  }
  function drawField() {
    const area = surface('visual');
    if (!area) return;
    const {ctx,w,h} = area;
    const phase = elapsed/2700;
    const points = lines[selected];
    const at = i => h*(.46 - points[i]*.064);
    const left = 8, span = w - 16;
    ctx.lineJoin='round';ctx.lineCap='round';
    for(let layer=-21;layer<=21;layer++) {
      const k=layer/21;
      ctx.beginPath();
      ctx.strokeStyle = layer < 0 ? '#d3e4fc' : '#88b7f8';
      ctx.globalAlpha = (.19+.53*(1-Math.abs(k))) * (selected===3?.38:1);
      ctx.lineWidth = .92;
      for (let i=0;i<=180;i++) {
        const u=i/180;
        const j=Math.round(Math.max(0,Math.min(180,i+18*k*Math.sin(u*5+phase))));
        const y=at(j)+k*h*(.24+.082*Math.cos(6.1*u-2*k+phase)+.04*Math.sin(13*u+phase));
        const x=left+span*u;
        if(i===0)ctx.moveTo(x,y);else ctx.lineTo(x,y);
      }
      ctx.stroke();
    }
    ctx.globalAlpha=1;
    ctx.beginPath();
    points.forEach((v,i)=>{
      const x=left+span*i/180;
      if(i)ctx.lineTo(x,at(i));else ctx.moveTo(x,at(i));
    });
    ctx.strokeStyle='#0c1017';ctx.lineWidth=11;ctx.stroke();
    ctx.strokeStyle='#438cff';ctx.lineWidth=5;ctx.stroke();
    for(const [f] of tunings[selected].bands) {
      const i=Math.round(Math.log10(f/20)*60);
      for(const [r,c] of [[10,'#0c1017'],[7,'#438cff'],[3,'white']]) {
        ctx.fillStyle=c;ctx.beginPath();ctx.arc(left+span*i/180,at(i),r,0,Math.PI*2);ctx.fill();
      }
    }
  }
  function drawTrack() {
    const seconds=duration();
    const pos=media.currentTime||0;
    const ratio=seconds?pos/seconds:0;
    skip.max=String(seconds || 1);
    skip.value=String(pos);
    skip.disabled=!seconds || media.readyState===0;
    get('clock').textContent=stamp(pos)+' / '+stamp(seconds);
    const area=surface('wave');
    if(!area)return;
    const {ctx,w,h}=area;
    const count=Math.max(25,Math.floor(w/4));
    for(let i=0;i<count;i++){
      const x=i*w/count;
      const a=trackURL ? .45 : levels[Math.floor(i/count*levels.length)]/100;
      const height=trackURL?3:Math.max(3,a*(h-3));
      ctx.fillStyle=i/count<=ratio?'#539cff':'#485871';
      ctx.fillRect(x,(h-height)*.5,trackURL?4:2.2,height);
    }
    ctx.fillStyle='#dceaff';
    ctx.fillRect(Math.round(ratio*(w-2)),0,2,h);
  }
  function update(now) {
    if(media.paused)return;
    if(!reduced.matches && now-previous>40) {
      elapsed += last ? Math.min(85,now-last) : 0;
      last=now;previous=now;
      drawField();drawTrack();
    }
    if(!reduced.matches)frame=requestAnimationFrame(update);
  }
  reduced.addEventListener?.('change',()=>{
    if(!media.paused)setPlaying(true);
  });
  modeButtons.forEach((button,i)=>button.addEventListener('click',()=>choose(i)));
  document.addEventListener('keydown',e=>{
    if(e.repeat||e.ctrlKey||e.altKey||e.metaKey||e.shiftKey||e.target.matches('input,textarea,select,[contenteditable]'))return;
    if(/^[123]$/.test(e.key))choose(Number(e.key)-1);
  });
  function selection(selector,apply) {
    const controls=all(selector);
    controls.forEach(button=>button.addEventListener('click',()=>{
      controls.forEach(item=>item.setAttribute('aria-pressed',String(item===button)));
      apply(button);
    }));
  }
  selection('[data-shot]',b=>{
    get('screen').src=b.dataset.shot;
    get('screen').alt=b.textContent+' · Pocket EQ';
  });
  selection('[data-preset]',b=>{
    const base='examples/'+b.dataset.preset;
    get('card-preview').src=base+'.png';
    get('card-preview').alt=b.textContent+' · PEQ';
    get('card').href=base+'.png';
    get('txt').href=base+'.txt';
  });
  window.addEventListener('resize',()=>{drawField();drawTrack();});
  choose(0);drawTrack();
})();
