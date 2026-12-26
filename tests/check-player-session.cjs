'use strict';
// Optional endurance test for an exported example player. Use the bundled
// demo in an isolated, muted browser. All network access is blocked.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const {performance}=require('node:perf_hooks');
const {setTimeout:delay}=require('node:timers/promises');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
const opts=Object.fromEntries(process.argv.slice(2).map(arg=>{
  const [key,...data]=arg.replace(/^--/,'').split('=');
  return [key,data.join('=')];
}));
const file=path.resolve(opts.page||path.join(__dirname,'../Build/Tests/listen-samples.html'));
const report=path.resolve(opts.out||path.join(__dirname,'../Build/Browser/Session'));
const executablePath=opts.browser||process.env.TONEDECK_BROWSER||
  path.join(process.env['ProgramFiles(x86)']||'C:\\Program Files (x86)','Microsoft/Edge/Application/msedge.exe');
const seconds=Number(opts.seconds||100),every=Number(opts.every||10);
assert.ok(Number.isFinite(seconds) && seconds>0 && seconds<=28800);
assert.ok(Number.isFinite(every) && every>=1 && every<=60);
const source=pathToFileURL(file).href;
const markup=fs.readFileSync(file,'utf8');
assert.ok(markup.includes('class ToneBank') && markup.includes("connect-src 'none'") &&
  markup.includes('data:audio/mpeg;base64,') && !markup.includes('<meta name="tonedeck-presets"'),
  'Use a standalone public player, without a document handoff');
fs.mkdirSync(report,{recursive:true});
const csv=path.join(report,'session-'+new Date().toISOString().replace(/[-:.]/g,'')+'.csv');

async function run(){
  const browser=await chromium.launch({headless:true,chromiumSandbox:true,executablePath,
    args:['--mute-audio','--disable-background-networking','--disable-sync','--no-first-run','--enable-precise-memory-info']});
  try {
    const errors=[];
    const context=await browser.newContext({reducedMotion:'reduce',serviceWorkers:'block',locale:'zh-CN'});
    await context.route('**/*',route=>{
      const addr=route.request().url();
      if (addr===source || /^(?:data|blob):/.test(addr)) return route.continue();
      errors.push('Unexpected external request');
      return route.abort();
    });
    const page=await context.newPage();
    page.setDefaultTimeout(15000);
    page.on('pageerror',e=>errors.push(e.message));
    page.on('crash',()=>errors.push('Page crashed'));
    page.on('console',msg=>{if (msg.type()==='error') errors.push(msg.text().slice(0,160));});
    await page.goto(source);
    await page.locator('#graph .response').waitFor();
    assert.deepEqual(errors,[]);
    assert.ok(await page.locator('#audio').evaluate(el=>el.paused));
    await page.evaluate(()=>{
      const build=ToneBank.prototype.build;
      ToneBank.prototype.build=function(...args){
        if (!window.probe) {
          const meter=this.context.createAnalyser();
          meter.fftSize=2048;
          this.master.connect(meter);
          window.probe={bank:this,meter,rebuilds:0,signal:new Float32Array(meter.fftSize)};
        }
        window.probe.rebuilds++;
        return build.apply(this,args);
      };
    });
    const hit=id=>page.locator('#'+id).click();
    const preset=i=>page.locator('[data-mode="'+i+'"]').click();
    const seek=secs=>page.locator('#seek').evaluate((s,v)=>{
      s.value=v;
      s.dispatchEvent(new Event('input'));
    },secs);
    await hit('play');
    await page.waitForFunction(()=>window.probe && document.getElementById('audio').currentTime>.18);
    const header=['utc','seconds','cycle','case','preset','context_s','track_s','peak','bank_paths',
      'retired','path_builds','elements','js_heap','work_ms','errors'];
    fs.writeFileSync(csv,header.join(',')+'\n',{flag:'wx'});
    console.log(path.basename(executablePath),browser.version(),path.basename(csv));
    const start=performance.now();
    let lastContext=-1;
    let n=0;
    const scenarios=['switch','edit','blind','loop','viewport','rapid','volume','replay'];
    while (performance.now()-start<seconds*1000) {
      const begin=performance.now();
      const test=scenarios[n%scenarios.length];
      const round=Math.floor(n/scenarios.length);
      const chosen=round%3;
      if (test==='switch') {
        await preset((chosen+1)%3);
        await preset(chosen);
        await hit('previous');
        await hit('previous');
      } else if (test==='edit') {
        await hit('fine-toggle');
        await hit('fine-plus');
        await hit('fine-reference');
        await hit('fine-reference');
        await hit('fine-undo');
        await hit('fine-redo');
        await hit('fine-reset');
        await hit('fine-toggle');
      } else if (test==='blind') {
        await hit('blind-start');
        await hit('same-preamp');
        await hit('sample-B');
        await hit('sample-X');
        await hit('answer-A');
        await hit('exit-test');
      } else if (test==='loop') {
        await seek(4);
        await hit('loop');
        await seek(6);
        await hit('loop');
        await seek(5.86);
        await page.waitForFunction(()=>{const a=document.getElementById('audio');return !a.seeking && a.currentTime>=3.95 && a.currentTime<5.75;});
        await hit('loop');
      } else if (test==='viewport') {
        const [width,height]=[[350,745],[1366,768],[820,1040],[980,710]][round%4];
        await page.setViewportSize({width,height});
        await preset(3);
        await preset(chosen);
      } else if (test==='rapid') {
        await hit('fine-toggle');
        await page.locator('#fine-gain').evaluate(async slider=>{
          slider.dispatchEvent(new PointerEvent('pointerdown'));
          for (let k=0;k<12;k++) {
            slider.value=String(-1+k*.2);
            slider.dispatchEvent(new Event('input',{bubbles:true}));
            await new Promise(ok=>requestAnimationFrame(ok));
          }
          slider.dispatchEvent(new PointerEvent('pointerup'));
        });
        await hit('fine-undo');
        await hit('fine-toggle');
      } else if (test==='volume') {
        await hit('mute');
        assert.equal(await page.locator('#volume').inputValue(),'0');
        await hit('mute');
      } else if (test==='replay') {
        await hit('play');
        await page.waitForFunction(()=>document.getElementById('audio').paused);
        await hit('play');
      }
      // Both the DOM and the signal must settle after the transition.
      await page.waitForFunction(()=>{
        const {bank,meter,signal}=window.probe;
        meter.getFloatTimeDomainData(signal);
        return !bank.retired.size && !document.getElementById('audio').paused &&
          document.getElementById('play').getAttribute('aria-pressed')==='true' &&
          signal.some(v=>Math.abs(v)>.0001);
      });
      const data=await page.evaluate(()=>{
        const {bank,meter,signal,rebuilds}=window.probe;
        meter.getFloatTimeDomainData(signal);
        return {
          preset:bank.index, ui:document.getElementById('listen').dataset.setting,
          time:bank.context.currentTime, track:document.getElementById('audio').currentTime,
          state:bank.context.state, paths:bank.paths.length,retired:bank.retired.size,rebuilds,
          peak:Math.max(...signal.map(Math.abs)), elements:document.getElementsByTagName('*').length,
          heap:performance.memory?.usedJSHeapSize||0,
          drift:document.querySelectorAll('.presets .modified').length,
          overflow:document.documentElement.scrollWidth-innerWidth
        };
      });
      const end=performance.now();
      fs.appendFileSync(csv,[new Date().toISOString(),((end-start)/1000).toFixed(2),++n,test,data.preset,
        data.time.toFixed(3),data.track.toFixed(3),data.peak.toFixed(6),data.paths,data.retired,data.rebuilds,
        data.elements,data.heap,Math.round(end-begin),errors.length].join(',')+'\n');
      assert.deepEqual(errors,[]);
      assert.equal(data.state,'running');
      assert.equal(data.paths,4);
      assert.equal(data.retired,0);
      assert.equal(data.preset,chosen);
      assert.equal(data.ui,String(chosen));
      assert.equal(data.drift,0);
      assert.ok(data.time>lastContext && Number.isFinite(data.peak) && data.overflow<=1);
      lastContext=data.time;
      const remaining=Math.min(seconds*1000-(end-start),every*1000-(end-begin));
      if(remaining>0) await delay(remaining);
    }
    await hit('play');
    assert.deepEqual(errors,[]);
    assert.ok(await page.locator('#audio').evaluate(el=>el.paused));
    console.log('PASS '+n+' local player cycles in '+Math.round((performance.now()-start)/1000)+' seconds, no external requests');
  } finally { await browser.close(); }
}
run().catch(err=>{console.error(err);process.exitCode=1;});
