'use strict';
// Exercise the single-file player without a web server or a live audio output.
const fs=require('node:fs');
const path=require('node:path');
const assert=require('node:assert/strict');
const {pathToFileURL}=require('node:url');
const engines=require('playwright-core');
const measureResponse=require('./audio-response.cjs');
const downloadFile=require('./download.cjs');

const [engine='firefox',folder='Build/Tests',output='Build/Portable-'+engine]=process.argv.slice(2);
const out=path.resolve(output);
const root=path.resolve(folder);
const errors=[];
let count=0;
function check(value,note) { assert.ok(value,note); count++; }

function player(lang) {
  const match=fs.readdirSync(root).filter(file=>
    file==='listen-samples'+(lang==='en'?'-en':'')+'.html' ||
    /^ToneDeck-v\d+\.\d+\.\d+-beta\.\d+-player-(zh|en)\.html$/.test(file) && file.endsWith('-'+lang+'.html'));
  assert.equal(match.length,1,'use a folder with exactly one pair of sample players');
  return pathToFileURL(path.join(root,match[0])).href;
}

async function inspect(page) {
  return page.evaluate(async()=>{
    await document.fonts.ready;
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
    const centers=Array.from(document.querySelectorAll('[data-mode]'),button=>{
      const b=button.getBoundingClientRect();
      const title=button.querySelector('span');
      const range=document.createRange();
      range.selectNodeContents(title);
      const t=range.getBoundingClientRect();
      return [b.left+scrollX,b.top+scrollY,b.width,b.height,t.left+t.width/2+scrollX,t.top+t.height/2+scrollY];
    });
    const labels=[...document.querySelectorAll('[data-mode] span,#fine button,#fine-tools button,#fine-db')];
    return {
      centers,
      overflow:document.documentElement.scrollWidth-innerWidth,
      clipped:labels.filter(el=>el.getClientRects().length && el.scrollWidth>el.clientWidth+1).map(el=>el.id||el.textContent),
      marked:[...document.querySelectorAll('[data-mode][aria-pressed="true"]')].map(el=>el.dataset.mode),
      paused:document.querySelector('#audio').paused,
      graph:document.querySelector('#graph .response').getTotalLength()>100
    };
  });
}

async function run() {
  if (!['chromium','webkit','firefox'].includes(engine)) throw Error('Expected firefox, webkit or chromium');
  fs.mkdirSync(out,{recursive:true});
  const options={headless:true};
  if (engine==='chromium') {
    options.executablePath=process.env.TONEDECK_BROWSER ||
      path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe');
    options.chromiumSandbox=true;
    options.args=['--mute-audio','--disable-background-networking','--disable-sync'];
  }
  const browser=await engines[engine].launch(options);
  console.log(engine+' '+browser.version());
  const summary={engine,version:browser.version(),views:[]};
  try {
    const context=await browser.newContext({locale:'zh-CN',hasTouch:true,deviceScaleFactor:2,
      serviceWorkers:'block',reducedMotion:'reduce',acceptDownloads:true});
    const input={zh:player('zh'),en:player('en')};
    await context.route('**/*',route=>{
      const u=route.request().url();
      if (Object.values(input).includes(u)||/^(data|blob):/.test(u)) return route.continue();
      errors.push('Unexpected network request '+new URL(u).protocol);
      return route.abort();
    });
    const page=await context.newPage();
    page.setDefaultTimeout(12000);
    page.on('pageerror',err=>errors.push(err.message));
    for(const lang of ['zh','en']){
      const click=id=>page.locator('#'+id).tap();
      await page.goto(input[lang]);
      await page.locator('#graph .response').waitFor({state:'attached'});
      check(await page.locator('html').getAttribute('lang')===(lang==='zh'?'zh-CN':'en'),'locale '+lang);
      check(await page.locator('[data-mode]').count()===4,'four choices '+lang);
      for(const [width,height] of [[1280,760],[390,844],[320,640]]){
        const label=lang+' '+width;
        await page.setViewportSize({width,height});
        await page.evaluate(()=>window.scrollTo(0,0));
        const base=await inspect(page);
        check(base.overflow<=1&&!base.clipped.length,label+' layout '+JSON.stringify(base));
        check(base.paused && base.graph,label+' paused with curve');
        let maxShift=0;
        for(const id of [1,2,3,0]){
          await page.locator('[data-mode="'+id+'"]').tap();
          const result=await inspect(page);
          check(result.marked.join()===String(id),label+' tap '+id);
          check(result.overflow<=1&&!result.clipped.length,label+' clipping after '+id);
          maxShift=Math.max(maxShift,...result.centers.flat().map((value,i)=>Math.abs(value-base.centers.flat()[i])));
          check(maxShift<.3,label+' position drift '+maxShift);
        }
        await click('fine-toggle');
        await click('fine-plus');
        const active=await inspect(page);
        check(active.overflow<=1 && !active.clipped.length,label+' tuning '+active.clipped);
        check(await page.locator('#graph .reference').count()===1,label+' overlay');
        if(width===390) await page.screenshot({path:path.join(out,lang+'-touch.png')});
        await click('fine-reference');
        check(await page.locator('#fine-gain').isDisabled(),label+' original read only');
        await click('fine-reference');
        await click('fine-undo');
        check(await page.locator('#fine-reset').isDisabled(),label+' restored original');
        await click('fine-toggle');
        summary.views.push({lang,width,height,maxShift});
      }
      await click('fine-toggle');
      await click('fine-plus');
      const file=await downloadFile(page,()=>click('fine-export'));
      const text=fs.readFileSync(await file.path(),'ascii');
      check(file.suggestedFilename().endsWith('.txt') && text.startsWith('Preamp: ') &&
        text.split('\r\n').length===12,lang+' TXT download');
      fs.writeFileSync(path.join(out,lang+'-edited.txt'),text);
      await file.delete();
      await click('fine-toggle');
      await click('blind-start');
      check(await page.locator('#chart').isHidden(),lang+' blind hides plot');
      await click('exit-test');
      check(await page.locator('#audio').evaluate(media=>media.paused),lang+' tests did not start audio');
      const features=await page.evaluate(()=>({
        realtime:!!(window.AudioContext || window.webkitAudioContext),
        offline:typeof OfflineAudioContext==='function'
      }));
      summary.features=features;
      if (!features.realtime) {
        await click('play');
        check((await page.locator('#load-status').innerText()).includes('Web Audio'),
          lang+' missing audio engine is reported separately from a bad file');
        check(await page.locator('#audio').evaluate(media=>media.paused) &&
          await page.locator('#play').getAttribute('aria-busy')==='false',lang+' missing engine stays paused');
        console.log(lang+' Web Audio unavailable. Checked the recovery message only.');
      }
      if(lang==='en') {
        if (features.offline) await measureResponse(page,check,out);
        else console.log('SKIP numeric response. OfflineAudioContext unavailable in this runtime.');
      }
    }
    check(errors.length===0,errors.join(' | '));
    summary.checks=count;
    fs.writeFileSync(path.join(out,'portable.json'),JSON.stringify(summary,null,2)+'\n');
    console.log('PASS '+count+' standalone player checks');
    await context.close();
  }finally{await browser.close();}
}
run().catch(e=>{console.error(...errors,e);process.exitCode=1;});
