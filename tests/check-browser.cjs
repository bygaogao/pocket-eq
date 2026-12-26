'use strict';
// Run from the project in a separate, muted headless browser. Requires playwright-core.
// The default target is a loopback-only server for the files under docs.
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { pathToFileURL } = require('node:url');
const assert = require('node:assert/strict');
const { chromium } = require('playwright-core');
const downloadFile=require('./download.cjs');

const options=Object.fromEntries(process.argv.slice(2).map(arg=>{
  const [k,...rest]=arg.replace(/^--/,'').split('=');
  return [k,rest.length?rest.join('='):true];
}));
const site=path.resolve(options.docs||path.join(__dirname,'../docs'));
const out=path.resolve(options.out||path.join(__dirname,'../Build/Browser'));
const executablePath=options.browser || process.env.TONEDECK_BROWSER ||
  path.join(process.env['ProgramFiles(x86)']||'C:\\Program Files (x86)','Microsoft/Edge/Application/msedge.exe');
fs.mkdirSync(out,{recursive:true});
const mime={
  '.html':'text/html;charset=utf-8','.js':'application/javascript;charset=utf-8',
  '.css':'text/css;charset=utf-8','.svg':'image/svg+xml','.png':'image/png',
  '.mp3':'audio/mpeg','.mp4':'video/mp4','.vtt':'text/vtt','.txt':'text/plain','.woff2':'font/woff2'
};
const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://127.0.0.1');
  const target=path.resolve(site,url.pathname.slice(1)||'index.html');
  if (!target.startsWith(site+path.sep) || !mime[path.extname(target)] || !fs.existsSync(target) ||
      !fs.statSync(target).isFile() || req.method!=='GET') return res.writeHead(404).end();
  let content=fs.readFileSync(target), status=200;
  const headers={'content-type':mime[path.extname(target)],'accept-ranges':'bytes'};
  if (req.headers.range) {
    const range=/^bytes=(\d+)-(\d*)$/.exec(req.headers.range);
    if (!range || +range[1]>=content.length) return res.writeHead(416).end();
    const start=+range[1],end=range[2]?Math.min(content.length-1,+range[2]):content.length-1;
    headers['content-range']='bytes '+start+'-'+end+'/'+content.length;
    content=content.subarray(start,end+1);
    status=206;
  }
  headers['content-length']=content.length;
  res.writeHead(status,headers).end(content);
});

let passed=0;
const check=(ok,label)=>{assert.ok(ok,label);passed++;};
async function capture(page,name,fullPage=false) {
  await page.evaluate(()=>document.fonts.ready);
  await page.screenshot({path:path.join(out,name+'.png'),fullPage,animations:'disabled'});
}

async function run() {
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const origin='http://127.0.0.1:'+server.address().port;
  let browser;
  try {
    browser=await chromium.launch({headless:true,chromiumSandbox:true,executablePath,args:[
      '--mute-audio','--disable-background-networking','--disable-sync','--no-first-run','--no-default-browser-check'
    ]});
    const context=await browser.newContext({locale:'zh-CN',reducedMotion:'reduce',serviceWorkers:'block'});
    console.log('Testing '+path.basename(executablePath)+' '+browser.version());
    const errors=[];
    await context.route('**/*',route=>{
      const url=route.request().url();
      if (url.startsWith(origin+'/') || /^(data|blob):/.test(url) || (options.offline && url.startsWith(
          pathToFileURL(path.resolve(options.offline)+path.sep).href))) return route.continue();
      errors.push('Unexpected external resource: '+new URL(url).origin);
      return route.abort();
    });
    const page=await context.newPage();
    page.setDefaultTimeout(8000);
    page.on('pageerror',err=>errors.push(err.message));
    page.on('response',r=>{if (r.status()>=400) errors.push('HTTP '+r.status()+' '+r.url());});
    if (options.offline && !options.audit) await checkOffline(context,errors);
    for (const lang of (options.audit || options.selection || options.audio || options.fine || options.interaction || options.offlineOnly?[]:['zh','en'])) {
      const initial=lang==='zh'?'/zh.html':'/index.html';
      await page.setViewportSize({width:1440,height:900});
      await page.goto(origin+initial);
      check((await page.title()).includes('ToneDeck'),'product title '+lang);
      await page.waitForSelector('#graph .response');
      await capture(page,lang+'-desktop');
      await capture(page,lang+'-full',true);
      for (const [width,height] of [[1280,720],[1024,768],[920,740],[820,1180],[600,970],[390,844],[360,760],[320,640]]) {
        await page.setViewportSize({width,height});
        await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
        const state=await page.evaluate(()=>({
          width:document.documentElement.scrollWidth,viewport:window.innerWidth,
          labels:[...document.querySelectorAll('.presets button span, .tabs button, .title-line h1, #previous span')].filter(item=>
            item.scrollWidth>item.clientWidth+1).map(item=>item.textContent),
          art:document.querySelector('.arm').naturalWidth,
          play:document.getElementById('play').getBoundingClientRect().bottom
        }));
        check(state.width<=state.viewport+1,'no horizontal overflow '+lang+' '+width);
        check(state.labels.length===0,'uncropped '+lang+' '+width+' '+state.labels.join(','));
        check(state.art>0,'turntable parts loaded '+width);
        if (width<=390 || width>=1024) check(state.play<=height+1,'play button in first viewport '+lang+' '+width);
        if ([1280,920,820,390,320].includes(width)) await capture(page,lang+'-'+width);
      }
    }
    if (options.selection) {
      await require('./selection.cjs')(page,origin,check);
    } else if (options.audit) {
      await require('./accessibility.cjs')(page,origin,out,options.offline);
    } else if (options.fine) {
      await checkFine(page,origin);
    } else if (options.audio) {
      await page.goto(origin+'/zh.html');
      await measureAudio(page);
      await audioErrors(page,origin);
    } else if (!options.layout && !options.offlineOnly) {
      await exercises(page,context,origin);
      await audioErrors(page,origin);
      await checkFine(page,origin);
      if (!options.interaction) await require('./selection.cjs')(page,origin,check);
    }
    check(!errors.length,'Page errors: '+errors.join(', '));
    console.log('PASS '+passed+' browser checks');
  } finally {
    if (browser) await browser.close();
    server.close();
  }
}
run().catch(err=>{console.error(err);process.exitCode=1;});

// A codec error should never be suggested when the engine or rate is missing.
async function audioErrors(page,origin) {
  for (const lang of ['zh','en']) for (const kind of ['absent','filter','rate']) {
    await page.goto(origin+(lang==='zh'?'/zh.html':'/index.html'));
    await page.waitForSelector('#graph .response');
    await page.evaluate(failure=>{
      class Stub {
        constructor() {
          this.sampleRate=failure==='rate'?32000:48000;
          if (failure==='filter') this.createIIRFilter=null;
        }
        addEventListener() {}
        async close() { this.state='closed'; }
        createMediaElementSource() { throw Error('unexpected source'); }
        createIIRFilter() { throw Error('unexpected filter'); }
      }
      window.AudioContext=window.webkitAudioContext=failure==='absent'?undefined:Stub;
    },kind);
    await page.locator('#play').click();
    const state=await page.locator('#load-status').innerText();
    check(state.includes(kind==='rate'?'44.1':'Web Audio'),lang+' specific recovery '+kind+' '+state);
    check(await page.locator('#audio').evaluate(el=>el.paused) &&
      await page.locator('#play').getAttribute('aria-busy')==='false',lang+' stays paused '+kind);
    await page.locator('[data-mode="1"]').click();
    check(await page.locator('[data-mode="1"]').getAttribute('aria-pressed')==='true',
      lang+' presets remain available '+kind);
  }
}

async function exercises(page,context,origin) {
  await page.setViewportSize({width:1280,height:780});
  await page.goto(origin+'/zh.html');
  await page.waitForSelector('#graph .response');
  await probe(page);
  const state=()=>page.locator('#audio').evaluate(media=>({
    paused:media.paused, seconds:media.currentTime, loop:media.loop, duration:media.duration
  }));
  const mode=()=>page.locator('#listen').getAttribute('data-setting');
  const press=key=>page.keyboard.press(key);
  const select=i=>page.locator('[data-mode="'+i+'"]').click();
  const setFile=(selector,name,mimeType,buffer)=>page.locator(selector)
    .setInputFiles({name,mimeType,buffer:Buffer.from(buffer)});
  const preset=(text,name='Preset.txt')=>setFile('#preset-file',name,'text/plain',text);
  const value=fs.readFileSync(path.join(site,'examples/Live.txt'),'utf8');
  const playing=()=>page.waitForFunction(()=>!document.getElementById('audio').paused &&
    document.getElementById('play').getAttribute('aria-pressed')==='true' && document.getElementById('audio').currentTime>.15);
  const stopped=()=>page.waitForFunction(()=>document.getElementById('audio').paused &&
    document.getElementById('play').getAttribute('aria-pressed')==='false');
  const waitTitle=title=>page.waitForFunction(expected=>document.getElementById('mode-name').textContent===expected,title);
  check((await state()).paused && await mode()==='0','nothing autoplays');
  await page.locator('#play').click();
  await playing();
  await sound(page);
  const beginning=await state();
  check(beginning.loop && beginning.duration>23 && beginning.duration<25,'sample is loaded and looping');
  await select(1);
  check((await state()).seconds>=beginning.seconds && !(await state()).paused,'the same track runs through a switch');
  await press('3');
  check(await mode()==='2','keyboard preset');
  await press('Backspace');
  check(await mode()==='1','compare last two settings');
  await page.locator('#previous').click();
  check(await mode()==='2','A/B is bidirectional');
  await press('0');
  check(await mode()==='3' && await page.locator('#load-preset').isHidden() &&
    await page.locator('.marker').count()===0,'reference path stays unfiltered');
  await select(0);
  await page.locator('#seek').focus();
  await press('2');
  check(await mode()==='0','input interaction has priority over shortcuts');
  await page.locator('#seek').evaluate(el=>{el.value='9.3';el.dispatchEvent(new Event('input'));});
  check((await state()).seconds>9,'seeking updates the source');
  const seek=seconds=>page.locator('#seek').evaluate((el,n)=>{el.value=n;el.dispatchEvent(new Event('input'));},seconds);
  await page.locator('#play').click();
  await stopped();
  await seek(3);
  const loop=page.locator('#loop');
  await loop.click();
  check(await loop.getAttribute('aria-pressed')==='mixed','mark A without starting playback');
  await loop.click();
  check(await page.locator('#load-status').isVisible() && (await state()).paused,'very short loop rejected');
  await seek(4.5); await loop.click();
  check(await loop.getAttribute('aria-pressed')==='true' && (await state()).paused,'loop selected with two boundaries');
  await page.locator('#play').click(); await playing();
  await select(2);
  check(await loop.getAttribute('aria-pressed')==='true','a preset switch preserves the segment');
  await seek(4.3);
  await page.waitForFunction(()=>{const t=document.getElementById('audio').currentTime;return t>=2.99 && t<3.4;});
  check(!(await state()).paused,'the marked passage replays');
  await loop.click();
  check(await loop.getAttribute('aria-pressed')==='false','release the loop');
  await select(0);
  await page.locator('#blind-start').click();
  check(await page.locator('#chart').isHidden() && await page.locator('#blind').isVisible() &&
    await page.locator('#listen').getAttribute('data-setting')==='blind','ABX conceals filter graphs and colors');
  check(await page.locator('#answer-A').isDisabled(),'cannot answer without playing X');
  await page.locator('#same-preamp').click();
  check(await page.locator('#same-preamp').getAttribute('aria-pressed')==='true','optional matching of the two preamps');
  await page.locator('#sample-B').click();
  const immediate=await page.evaluate(()=>{
    document.getElementById('sample-X').click();
    return document.getElementById('answer-A').disabled;
  });
  check(immediate,'selecting X does not count as hearing its output in the same frame');
  await page.waitForSelector('#answer-A:enabled');
  check(await page.locator('#sample-X').getAttribute('aria-pressed')==='true' &&
    await page.locator('#answer-A').isEnabled(),'X has a neutral visual state');
  await capture(page,'blind');
  for (let step=0; step<5; step++) {
    if (step) await press('x');
    await page.locator('#answer-A').click();
  }
  check(await page.locator('#results').isVisible() && await page.locator('#results li').count()===5,
    'show the five choices after the last judgment');
  await page.locator('#replay-test').click();
  check(await page.locator('#answer-B').isDisabled(),'new round requires a new X');
  await page.locator('#mute').click();
  await press('x');
  await page.waitForFunction(t=>document.getElementById('audio').currentTime>t+.32,await page.locator('#audio').evaluate(el=>el.currentTime));
  check(await page.locator('#answer-A').isDisabled(),'a muted X never counts as heard');
  await page.locator('#mute').click();
  await page.waitForSelector('#answer-B:enabled');
  await page.setViewportSize({width:320,height:740});
  await page.waitForFunction(()=>document.getElementById('play').getBoundingClientRect().bottom<innerHeight+1);
  check(await page.locator('#play').isVisible(),'the blind panel tracks a narrower viewport');
  await page.setViewportSize({width:1280,height:780});
  await press('Escape');
  check(await mode()==='0' && await page.locator('#chart').isVisible() && !(await state()).paused,
    'leaving a comparison restores exactly the active slot without pausing playback');
  await page.locator('#volume').evaluate(el=>{el.value='18';el.dispatchEvent(new Event('input'));});
  await page.locator('#mute').click();
  check(await page.locator('#volume').inputValue()==='0','mute player only');
  await page.locator('#mute').click();
  check(await page.locator('#volume').inputValue()==='18','recover volume after mute');
  await page.locator('#cursor').focus();
  await press('Home');
  check((await page.locator('#cursor').getAttribute('aria-valuetext')).startsWith('20 Hz'),'keyboard inspects the low end');
  await press('End');
  check((await page.locator('#cursor').getAttribute('aria-valuetext')).startsWith('20000 Hz'),'keyboard inspects the high end');
  await page.locator('#deck').click();
  await stopped();
  await page.locator('#blind-start').click();
  await page.locator('#sample-X').click();
  check(await page.locator('#answer-B').isDisabled(),'offline selection without playback never records a judgment');
  await page.locator('#exit-test').click();
  await page.locator('#deck').click();
  await playing();
  await select(1);
  await capture(page,'playing');
  await preset('Preamp: -1.0 dB\nFilter 2: ON LSC Fc 128 Hz Gain 5.125 dB Q .76\nFilter 6: ON HSC Fc 9900 Hz Gain 2 dB Q .88','ToneDeck-试音台.txt');
  await waitTitle('试音台');
  check(await page.locator('.marker').count()===2 && await page.locator('#pad').isVisible(),
    'custom shelf parameters and playback attenuation');
  check(!(await state()).paused,'changing the live filter does not restart the source');
  await preset('Preamp: -2.0 dB\nFilter 1: ON PK Fc 5 Hz Gain -8 dB Q 1');
  await page.waitForSelector('#preset-status.error');
  check(await page.locator('#mode-name').innerText()==='试音台','failed import leaves the prior curve');
  await preset('x'.repeat(32769));
  await page.waitForFunction(()=>document.getElementById('preset-status').innerText.includes('32 KB'));
  check(await page.locator('.marker').count()===2,'oversize rejected');
  await preset(value,'便携调音台第二版非常长文件名字测试在窄屏也要显示.txt');
  await page.waitForSelector('h1.custom');
  await page.setViewportSize({width:350,height:780});
  await capture(page,'custom-narrow');
  await page.locator('#menu').click();
  check(await page.locator('#sections').isVisible(),'mobile navigation opens');
  await page.keyboard.press('Escape');
  check(await page.locator('#sections').isHidden(),'mobile navigation closes from keyboard');
  const overflow=await page.evaluate(()=>({
    extra:document.documentElement.scrollWidth-window.innerWidth,
    nodes:[...document.querySelectorAll('*')].filter(n=>n.getBoundingClientRect().right>innerWidth+1)
      .map(n=>n.id||n.getAttribute('class')||n.localName).slice(0,10)
  }));
  check(overflow.extra<=0,'long user caption remains contained '+JSON.stringify(overflow));
  await page.locator('#restore-preset').click();
  await waitTitle('现场');
  check(await mode()==='1' && await page.locator('#preset-status').isHidden(),'restore the selected slot only');
  await page.locator('#deck').focus();
  const paste=text=>page.evaluate(value=>{
    const clipboard=new DataTransfer();
    clipboard.setData('text/plain',value);
    document.activeElement.dispatchEvent(new ClipboardEvent('paste',{clipboardData:clipboard,bubbles:true,cancelable:true}));
  },text);
  await paste('Unrelated notes');
  check(await page.locator('#mode-name').innerText()==='现场','ignore unrelated clipboard text');
  await paste(value);
  await waitTitle('粘贴的参数');
  check(await mode()==='1','paste a local TXT into the selected slot without a clipboard permission request');
  await page.locator('#restore-preset').click();
  await waitTitle('现场');
  await page.setViewportSize({width:1280,height:780});
  await setFile('#local','local sample.mp3','audio/mpeg',fs.readFileSync(path.join(site,'loop.mp3')));
  await stopped();
  check((await page.locator('#track').textContent())==='local sample.mp3','local audio starts paused');
  await page.waitForSelector('#wave[data-source="file"]');
  check((await state()).paused,'the selected file generates a waveform without starting playback');
  await capture(page,'file-wave');
  await page.locator('#play').click();
  await playing();
  check((await state()).seconds<5,'local audio starts at the beginning');
  await setFile('#local','invalid.mp3','audio/mpeg','No audio was supplied');
  await page.waitForSelector('#load-status.error');
  check(await page.locator('#wave').getAttribute('data-source')==='progress','an unsupported file drops the previous waveform');
  check((await state()).paused && await page.locator('#reset').isVisible(),'unsupported file is recoverable');
  await page.locator('#reset').click();
  check(await page.locator('#wave').getAttribute('data-source')==='demo','the bundled waveform returns with the demo');
  check(await page.locator('#track').innerText()==='Three Takes' && await page.locator('#reset').isHidden(),
    'switch back to the bundled demo');
  await page.locator('#play').click(); await playing();
  await page.locator('#play').click(); await stopped();
  for (const tab of await page.locator('[data-shot]').all()) {
    await tab.click();
    const path=await tab.getAttribute('data-shot');
    await page.waitForFunction(()=>document.getElementById('screen').naturalWidth>0);
    check((await page.locator('#screen').getAttribute('src'))===path,'select desktop preview '+path);
  }
  await page.locator('#preview').click();
  check(await page.locator('dialog[open]').count()===1,'image preview opens');
  await press('Escape');
  check(await page.locator('dialog[open]').count()===0,'dismiss preview with Escape');
  for (const card of ['Warm','Live','Vocal']) {
    await page.locator('[data-preset="'+card+'"]').click();
    await page.waitForFunction(()=>document.getElementById('card-preview').naturalWidth===1200);
    check((await page.locator('#card').getAttribute('href'))==='examples/'+card+'-zh.png' &&
      (await page.locator('#txt').getAttribute('href'))==='examples/'+card+'.txt','card and text agree for '+card);
  }
  await page.locator('#expand-card').click();
  await page.locator('#dismiss').click();
  check(await page.locator('dialog[open]').count()===0,'close full size card');
  await page.locator('summary').first().click();
  check(await page.locator('details[open]').count()===1,'expand a help topic');
  await measureAudio(page);
  await page.goto(origin+'/film.html');
  check(await page.locator('video').evaluate(video=>video.paused && video.controls && video.textTracks.length===2),
    'archived movie has playback controls and captions');
}

async function measureAudio(page) {
  await require('./audio-response.cjs')(page,check,out);
  // Probe preamp matching in the mixed output itself, including switching
  // while matched and reverting to the original file gain on exit.
  const levels=await page.evaluate(async()=>{
    const rate=48000;
    const ctx=new OfflineAudioContext(1,rate*1.5,rate);
    const source=ctx.createConstantSource();
    source.offset.value=.5;
    const model=gain=>TonePeq.analyze({gain,bands:[]},rate);
    const bank=new ToneBank(ctx,source,ctx.destination,[-4,-12,-8,-6.6].map(model),0,1);
    source.start();
    const stages=[
      ()=>bank.match(0,1),
      ()=>bank.select(1),
      ()=>{bank.match();bank.select(0);},
      ()=>bank.replace(0,model(-9)),
      ()=>bank.setVolume(.25)
    ];
    const ready=stages.map((stage,i)=>ctx.suspend((i+1)*.25).then(()=>{stage();return ctx.resume();}));
    const output=await ctx.startRendering();
    await Promise.all(ready);
    bank.dispose();
    const samples=output.getChannelData(0);
    const means=Array.from({length:6},(_,i)=>samples[Math.floor(rate*(.22+.25*i))]);
    let jump=0;
    for (let i=1;i<samples.length;i++) jump=Math.max(jump,Math.abs(samples[i]-samples[i-1]));
    return {means,jump};
  });
  const expected=[-4,-12,-12,-4,-9,-9];
  for (const [index,db] of expected.entries()) {
    const actual=20*Math.log10(levels.means[index]/(index===5?.125:.5));
    check(Math.abs(actual-db)<.001,'preamp and volume transition '+index+' at '+actual+' dB');
  }
  check(levels.jump<.001,'smooth gain changes including filter replacement');
  fs.writeFileSync(path.join(out,'levels.json'),JSON.stringify(levels,null,2));
}

// The offline page generated by the desktop editor should make no requests.
// Attach a silent analyzer at the test bank's master gain. A progressing media
// clock alone cannot identify a cross-origin playback path producing silence.
async function probe(page) {
  await page.evaluate(()=>{
    const build=ToneBank.prototype.build;
    ToneBank.prototype.build=function(...args) {
      if (!window.testMeter) {
        const meter=this.context.createAnalyser();
        meter.fftSize=2048;
        this.master.connect(meter);
        window.testMeter=meter;
        window.testBank=this;
      }
      return build.apply(this,args);
    };
  });
}

async function sound(page) {
  await page.waitForFunction(()=>{
    // Audio rendering and the DOM 'playing' event run on separate queues.
    // Require the signal and the visible playback state in the same frame.
    if (!window.testMeter || document.getElementById('audio').paused ||
        document.getElementById('play').getAttribute('aria-pressed')!=='true') return false;
    const samples=new Float32Array(testMeter.fftSize);
    testMeter.getFloatTimeDomainData(samples);
    return samples.some(n=>Math.abs(n)>.0001);
  });
}

async function checkOffline(context,errors) {
  for (const [name,labels,previous=1] of [
    ['listen-zero',['草稿','原声']],
    ['listen-one',['草稿','原声']],
    ['listen-samples',['人声','现场','暖厚','原声'],3],
    ['listen-samples-en',['Vocal','Live','Warm','Original'],3],
    ['listen-set-one',['预设 1','原声']],
    ['listen-set',['晨光','现场','暖听','原声']],
    ['listen-set-en',['A & B','<暖> 🎧','Flat']],
    ['listen-three',['草稿','原稿','对照','原声']],
    ['listen-english',['Draft','Reference','Flat']]
  ]) {
    const page=await context.newPage();
    page.setDefaultTimeout(8000);
    await page.setViewportSize({width:1280,height:752});
    const source=pathToFileURL(path.resolve(options.offline,name+'.html')).href;
    page.on('pageerror',err=>errors.push(err.message));
    page.on('console',msg=>{if (msg.type()==='error') errors.push(msg.text().slice(0,180));});
    page.on('request',req=>{
      if (!/^(?:data|blob):/.test(req.url()) && req.url()!==source) errors.push('Unexpected offline player resource');
    });
    await page.goto(source);
    // A neutral filter is a horizontal SVG path with a zero-height bounding box.
    await page.waitForSelector('#graph .response',{state:'attached'});
    check(await page.locator('#graph .response').evaluate(p=>p.getTotalLength()>100 &&
      getComputedStyle(p).stroke!=='none'),'audition response has a drawn stroke');
    check(await page.locator('#audio').evaluate(el=>el.paused),'offline player opens paused');
    const actual=await page.locator('[data-mode]:visible span').allTextContents();
    assert.deepEqual(actual,labels);
    passed++;
    if (name.startsWith('listen-set')) {
      check(await page.locator('#restore-preset').isHidden(),'saved labels are the original set');
      for(let i=labels.length-2;i>=0;i--) {
        await page.locator('[data-mode="'+i+'"]').click();
        check(await page.locator('#mode-name').textContent()===labels[i],'the set caption is literal text '+i);
      }
      if (labels.length>2) {
        await page.locator('[data-mode="1"]').click();
        await page.locator('[data-mode="0"]').click();
      }
      check(await page.locator('#mode-name > *').count()===0,'label has no nested markup');
    }
    await probe(page);
    await page.locator('#play').click();
    await sound(page);
    check(await page.locator('#play').getAttribute('aria-pressed')==='true','offline track has a nonzero filtered output');
    const levels=await page.evaluate(()=>window.testBank.paths.map(path=>20*Math.log10(path.preamp)));
    if (name.startsWith('listen-samples')) {
      check(Math.abs(levels[3]+6.6)<.0001,'public samples retain their calibrated reference');
    } else {
      check(Math.abs(levels[3]-Math.min(-1,levels[0]))<.0001,
        'editor Flat matches the opening draft input level, including listening trim');
      if (name==='listen-zero') check(Math.abs(levels[0]+1)<.0001 && levels[0]===levels[3],
        'a neutral draft and Flat must sound identical');
    }
    await capture(page,name);
    await page.locator('#previous').click();
    check(await page.locator('#mode-name').innerText()===labels[previous],'offline A/B picks the first reference');
    await page.locator('#previous').click();
    check(await page.locator('#mode-name').innerText()===labels[0],'offline A/B returns to the first preset');
    await page.locator('#blind-start').click();
    await page.locator('#sample-X').click();
    await page.waitForSelector('#answer-A:enabled');
    check(await page.locator('#answer-A').isEnabled() && await page.locator('#chart').isHidden(),
      'blind playback is available in the offline editor preview');
    await page.keyboard.press('Escape');
    await page.locator('#loop').click();
    await page.locator('#seek').evaluate(el=>{el.value='12';el.dispatchEvent(new Event('input'));});
    await page.locator('#loop').click();
    check(await page.locator('#loop').getAttribute('aria-pressed')==='true','offline capture retains repeat markers');
    await page.locator('#loop').click();
    await page.locator('#play').click();
    check(await page.locator('#audio').evaluate(el=>el.paused),'offline stop');
    await page.locator('#fine-toggle').click();
    await page.locator('#fine-plus').click();
    const download=await downloadFile(page,()=>page.locator('#fine-export').click());
    const content=fs.readFileSync(await download.path(),'ascii');
    check(content.startsWith('Preamp: ') && content.split('\r\n').length===12,'embedded player saves ten slots');
    fs.writeFileSync(path.join(out,name+'-edited.txt'),content,'ascii');
    await download.delete();
    await page.locator('#fine-toggle').click();
    if (name==='listen-samples') {
      await page.locator('#local').setInputFiles({
        name:'offline-sample.mp3',mimeType:'audio/mpeg',buffer:fs.readFileSync(path.join(site,'loop.mp3'))
      });
      await page.waitForSelector('#wave[data-source="file"]');
      check(await page.locator('#audio').evaluate(el=>el.paused),'a local preview stays paused while decoding its waveform');
      await page.locator('#play').click();
      await sound(page);
      await page.locator('#play').click();
      await page.locator('#reset').click();
      check(await page.locator('#wave').getAttribute('data-source')==='demo','recover embedded demo after local playback');
    }
    await page.setViewportSize({width:350,height:760});
    await capture(page,name+'-small');
    check(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'offline player fits on mobile');
    await page.close();
  }
}

async function checkFine(page,origin) {
  const guarded=()=>page.evaluate(()=>!window.dispatchEvent(new Event('beforeunload',{cancelable:true})));
  const source=[
    'Preamp: -4 dB',
    'Filter 8: OFF HSC Fc 19421.12345678 Hz Gain 0.12345678 dB Q 19.00000001',
    'Filter 3: ON PK Fc 1100.12345678 Hz Gain -1.06666666 dB Q 2.125',
    'Filter 1: ON LSC Fc 52 Hz Gain 3.5 dB Q 0.74',
    'Filter 10: ON HSC Fc 9001 Hz Gain 0.00000001 dB Q 0.55555555'
  ].join('\r\n');
  const click=id=>page.locator('#'+id).click();
  const value=()=>page.locator('#fine-db').textContent();
  const assign=async(text,name)=>{
    await page.locator('#preset-file').setInputFiles({name:name+'.txt',mimeType:'text/plain',buffer:Buffer.from(text)});
  };
  const download=async()=>{
    const file=await downloadFile(page,()=>click('fine-export'));
    check(file.suggestedFilename().endsWith('.txt') && !file.suggestedFilename().includes(':'),'plain text filename');
    const bytes=fs.readFileSync(await file.path());
    fs.writeFileSync(path.join(out,'edited.txt'),bytes);
    await file.delete();
    return bytes.toString('ascii');
  };
  await page.setViewportSize({width:1280,height:750});
  await page.goto(origin+'/zh.html');
  await page.waitForSelector('#graph .response');
  check(await page.locator('#fine-toggle').isVisible(),'audition can adjust gains');
  await probe(page);
  await assign(source,'微调样本');
  await page.waitForFunction(()=>document.querySelector('#mode-name').textContent==='微调样本');
  await click('play');
  await sound(page);
  await click('fine-toggle');
  check(await page.locator('#fine').isVisible() && await page.locator('#fine-band option').count()===4,
    'the preamp and exactly three active bands are available');
  check(await page.locator('#fine-undo').isDisabled() && await page.locator('#fine-reference').isDisabled(),
    'no edits on opening');
  check(!await guarded(),'an imported preset does not block navigation');
  await page.locator('#fine-band').selectOption('1');
  await click('fine-plus');
  check((await value()).includes('0.56666666'),'half dB preserves all other digits');
  check(await guarded(),'unsaved fine adjustments request confirmation before leaving');
  await page.setViewportSize({width:320,height:640});
  await capture(page,'fine-precision-320');
  check(await page.locator('#fine-db').evaluate(field=>field.scrollWidth<=field.clientWidth+1 &&
    field.getBoundingClientRect().right<=document.getElementById('fine-plus').getBoundingClientRect().left+1),
    'long decimal gains fit the step control');
  await page.setViewportSize({width:1280,height:750});
  check(await page.locator('#graph .reference').count()===1 && await page.locator('#graph .selected-marker').count()===1,
    'original trace and selected band are distinct');
  const file=await download();
  check(!await guarded(),'an explicit TXT download releases the prompt');
  check(file.split('\r\n').length===12 && file.includes(source.split('\r\n')[1]) &&
    file.includes('-0.56666666 dB') && !file.includes('微调样本'),'original indices, inactive values and ASCII TXT are retained');
  await click('fine-reference');
  check(await page.locator('#fine-reference').getAttribute('aria-pressed')==='true' &&
    await page.locator('#fine-plus').isDisabled() && (await value()).includes('1.06666666'),'the reference is read-only');
  await page.keyboard.press('Backspace');
  check((await value()).includes('0.56666666'),'keyboard returns to the edit');
  await click('fine-undo');
  check((await value()).includes('1.06666666') && await page.locator('#fine-reference').isDisabled(),'undo restores imported precision');
  await click('fine-redo');
  await page.locator('#fine-band').selectOption('0');
  await click('fine-plus');
  await capture(page,'fine-zh');
  check(await page.locator('#fine-margin').isEnabled(),'trim action depends on measured peak');
  await click('fine-margin');
  check(await page.locator('#pad').isHidden() && await page.locator('#fine-margin').isDisabled(),'reserve target applied to the draft');
  await click('fine-reset');
  check(await page.locator('#preamp').innerText()==='前级 −4.0 dB' && await page.locator('#fine-reference').isDisabled(),'restore original gains and preamp');
  await click('fine-undo');
  const range=page.locator('#fine-gain');
  const before=await value();
  await range.evaluate(el=>{
    el.dispatchEvent(new PointerEvent('pointerdown'));
    for (const number of [1,2,3,4,5,6]) {
      el.value=number; el.dispatchEvent(new Event('input',{bubbles:true}));
    }
    el.dispatchEvent(new PointerEvent('pointerup'));
  });
  await page.waitForFunction(()=>document.querySelector('#fine-db').textContent.includes('6.0'));
  await click('fine-undo');
  check(await value()===before,'a slider gesture is a single undo');
  await click('fine-toggle');
  check(await page.locator('[data-mode="0"]').evaluate(b=>b.classList.contains('modified')),'done keeps a marked draft');
  await page.keyboard.press('2');
  await page.keyboard.press('1');
  await click('fine-toggle');
  check(await value()===before,'each slot retains its settings');
  await page.keyboard.press('Escape');
  await assign('Preamp: -6 dB\nFilter 1: ON PK Fc 150 Hz Gain 1.5 dB Q 1','替换');
  await page.waitForSelector('#replace-confirm');
  await click('replace-keep');
  check(await page.locator('#mode-name').innerText()==='微调样本','replacement can be cancelled');
  await click('restore-preset');
  await click('replace-allow');
  check(await page.locator('#mode-name').innerText()==='人声','restore requires one explicit replacement');
  check(!await guarded(),'confirmed replacement releases the navigation guard');
  check(await page.locator('#audio').evaluate(el=>!el.paused && el.currentTime>0),'all adjustments preserve playback');
  await sound(page);
  await click('play');
  await assign('Preamp: -6 dB\nFilter 1: ON HSC Fc 20000 Hz Gain 12 dB Q .707','边界');
  await page.waitForFunction(()=>document.querySelector('#mode-name').textContent==='边界');
  check((await page.locator('#pad').innerText()).includes('−7.0 dB'),'preview trim includes the off-screen plateau');
  await click('fine-toggle');
  await click('fine-margin');
  check((await value()).includes('−13.0') && await page.locator('#pad').isHidden(),'reserve includes the entire spectrum');
  await click('fine-reset');
  await click('fine-toggle');
  await assign('Preamp: -6 dB\nFilter 1: ON LSC Fc 20 Hz Gain 12 dB Q 20','共振');
  await page.waitForFunction(()=>document.querySelector('#mode-name').textContent==='共振');
  await click('fine-toggle');
  check(await page.locator('#fine-margin').isDisabled() && await page.locator('#fine-margin').innerText()==='前级不足' &&
    (await page.locator('#pad').innerText()).includes('−30.5 dB'),'excessive off-screen resonance has no valid file preamp');
  await click('fine-toggle');
  await click('restore-preset');
  check(await page.locator('#preset-file').evaluate(e=>document.activeElement===e),'restoring returns focus to the file button');
  await page.keyboard.press('0');
  check(await page.locator('#fine-toggle').isHidden(),'switch directly from a file button to the immutable flat reference');
  for (const lang of ['en','zh']) {
    await page.goto(origin+(lang==='en'?'/index.html':'/zh.html'));
    await page.waitForSelector('#graph .response');
    await click('fine-toggle');
    await click('fine-plus');
    for (const width of [1440,1024,875,760,390,350,320]) {
      await page.setViewportSize({width,height:width>760?800:750});
      const state=await page.evaluate(()=>({
        size:document.documentElement.scrollWidth,
        bad:[...document.querySelectorAll('#fine button,#fine a,#fine-db,#fine-reference,#fine-reset,#mode-name')].filter(e=>
          e.scrollWidth>e.clientWidth+1 || e.getBoundingClientRect().right>innerWidth+1).map(e=>e.id)
      }));
      check(state.size<=width+1 && state.bad.length===0,'fine layout '+lang+' '+width+' '+state.bad.join(','));
      if ([1440,390,320].includes(width)) await capture(page,'fine-'+lang+'-'+width);
    }
    await click('fine-toggle');
    await page.keyboard.press('2');
    check(await guarded(),'another slot still has unexported edits '+lang);
    await click('fine-toggle');
    await click('fine-plus');
    const save=async key=>{
      const file=await downloadFile(page,()=>page.keyboard.press(key));
      const contents=fs.readFileSync(await file.path(),'utf8');
      check(file.suggestedFilename().endsWith('.txt') && contents.startsWith('Preamp: ') &&
        contents.includes('Filter 10:'),'keyboard exports the current TXT '+key);
      await file.delete();
    };
    await save('Control+s');
    check(await guarded(),'exporting one slot cannot discard another '+lang);
    await click('fine-toggle');
    await page.keyboard.press('1');
    await click('fine-toggle');
    await save('Meta+s');
    check(!await guarded(),'all edited slots exported '+lang);
    await click('fine-plus');
    check(await guarded(),'a later change reinstates the prompt '+lang);
    await click('fine-reference');
    check(await guarded(),'auditioning the original preserves protection '+lang);
    await click('fine-reference');
    await click('fine-undo');
    check(!await guarded(),'returning to the last export does not prompt '+lang);
    await click('fine-redo');
    await click('fine-reset');
    check(!await guarded(),'restoring the original needs no prompt '+lang);
  }
}
