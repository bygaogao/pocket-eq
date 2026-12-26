'use strict';
// Optional local audit. Install axe-core alongside playwright-core for --audit.
// Manual checks are still needed for screen readers, content and legibility.
const path=require('node:path');
const fs=require('node:fs');
const {pathToFileURL}=require('node:url');

module.exports=async function audit(page,origin,out,offline) {
  const source=fs.readFileSync(require.resolve('axe-core/axe.min.js'),'utf8');
  const report=[];
  const colors=[];
  // SVG and text over decorative backgrounds can legitimately be left for
  // review. Check the base paint pairs too, without inferring full compliance.
  async function paint(label) {
    const pairs=await page.evaluate(()=>{
      const style=selector=>getComputedStyle(document.querySelector(selector));
      const color=text=>text.match(/[\d.]+/g).slice(0,3).map(Number);
      const luminance=rgb=>rgb.map(n=>n/255).reduce((sum,v,i)=>
        sum+[.2126,.7152,.0722][i]*(v<=.04045?v/12.92:((v+.055)/1.055)**2.4),0);
      const data={};
      function add(key,ink,bg,opacity=1) {
        const paper=color(bg);
        const text=color(ink).map((n,i)=>opacity*n+(1-opacity)*paper[i]);
        const a=luminance(text),b=luminance(paper);
        data[key]=(Math.max(a,b)+.05)/(Math.min(a,b)+.05);
      }
      const paper=style('body').backgroundColor;
      for (const group of ['.presets','.samples','.choices','.tabs']) {
        const button=document.querySelector(group+' button[aria-pressed=true]');
        if (!button || !button.getClientRects().length) continue;
        const selected=getComputedStyle(button);
        const surface=group==='.tabs'?style('.desktop').backgroundColor:paper;
        add(group+'-fill',selected.backgroundColor,surface);
        add(group+'-selected',selected.color,selected.backgroundColor);
      }
      add('record',style('#side').fill,style('.label').backgroundColor);
      add('brand',style('.brand b').color,paper);
      if (!document.getElementById('controls').hidden) {
        add('axis',style('#graph .tick').fill,paper);
        add('trim',style('#pad').color,paper);
        if (!document.getElementById('fine').hidden)
          add('step',style('#fine-minus').color,style('.fine-step').backgroundColor);
      }
      if (document.querySelector('.build span')) {
        const divider=style('.build span');
        add('releaseDivider',divider.color,style('.desktop').backgroundColor,+divider.opacity);
      }
      return data;
    });
    colors.push({label,...pairs});
    fs.writeFileSync(path.join(out,'colors.json'),JSON.stringify(colors,null,2));
    for (const [name,ratio] of Object.entries(pairs)) {
      if (!Number.isFinite(ratio) || ratio<(name.endsWith('-fill')?3:4.5))
        throw Error(label+' '+name+' contrast '+ratio);
    }
  }
  async function inspect(label) {
    const findings=await page.evaluate(async()=>{
      await document.fonts.ready;
      const data=await axe.run(document,{
        runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21a','wcag21aa','wcag22aa','best-practice']},
        resultTypes:['violations','incomplete']
      });
      return {
        engine:data.testEngine.version,
        passed:data.passes.length,
        review:data.incomplete.map(r=>({rule:r.id,nodes:r.nodes.map(node=>node.target)})),
        issues:data.violations.map(r=>({
          rule:r.id,impact:r.impact,
          nodes:r.nodes.map(node=>({target:node.target,reason:node.failureSummary}))
        }))
      };
    });
    report.push({label,...findings});
    console.log(label+' '+findings.issues.map(issue=>issue.rule+' '+issue.nodes.length).join(', '));
    fs.writeFileSync(path.join(out,'accessibility.json'),JSON.stringify(report,null,2));
  }

  async function open(target,width,height) {
    await page.setViewportSize({width,height});
    await page.goto(target);
    await page.addScriptTag({content:source});
    await page.evaluate(()=>document.fonts.ready);
  }

  for(const lang of ['zh','en']) {
    const target=origin+(lang==='zh'?'/zh.html':'/index.html');
    await open(target,1280,800);
    await inspect(lang+' wide');
    for (const mode of [1,2,3,0]) {
      await page.locator('[data-mode="'+mode+'"]').click();
      await paint(lang+' '+mode);
    }
    await page.locator('#fine-toggle').click();
    await page.locator('#fine-plus').click();
    await paint(lang+' fine');
    await inspect(lang+' fine');
    await page.locator('#fine-toggle').click();
    await page.locator('#blind-start').click();
    await paint(lang+' blind');
    await inspect(lang+' blind');
    await page.setViewportSize({width:320,height:740});
    await page.screenshot({path:path.join(out,lang+'-blind-compact.png'),animations:'disabled'});
    await inspect(lang+' blind compact');
    await page.setViewportSize({width:1280,height:800});
    await page.locator('#exit-test').click();
    await page.emulateMedia({forcedColors:'active'});
    await page.screenshot({path:path.join(out,lang+'-contrast.png'),animations:'disabled'});
    await page.emulateMedia({forcedColors:'none'});
    await page.setViewportSize({width:360,height:800});
    await inspect(lang+' compact');
    await page.locator('#menu').click();
    await inspect(lang+' menu');
    await page.keyboard.press('Escape');
    await page.locator('#expand-card').click();
    await inspect(lang+' lightbox');
    await page.keyboard.press('Escape');
    await open(origin+(lang==='zh'?'/film-zh.html':'/film.html'),1280,800);
    await inspect(lang+' archive');
    if (offline) {
      const file='listen-samples'+(lang==='zh'?'':'-en')+'.html';
      await open(pathToFileURL(path.resolve(offline,file)).href,1280,760);
      await inspect(lang+' offline');
      const set='listen-set'+(lang==='zh'?'':'-en')+'.html';
      await open(pathToFileURL(path.resolve(offline,set)).href,1280,760);
      await inspect(lang+' saved set');
      await paint(lang+' saved set');
      await page.setViewportSize({width:320,height:690});
      await inspect(lang+' saved set compact');
      await paint(lang+' saved set compact');
    }
  }
  if (report.some(test=>test.issues.length)) throw Error('Review accessibility.json for the affected views');
  console.log('PASS axe-core '+report[0].engine+' in '+report.length+' views');
  console.log('PASS additional contrast samples in '+colors.length+' states');
};
