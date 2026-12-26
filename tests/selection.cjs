'use strict';
// Include the pressed state with normal motion enabled. Inspect document
// coordinates so automatic scrolling cannot hide a layout shift.
module.exports = async function selection(page,origin,check) {
  const state=async selector=>page.evaluate(async sel=>{
    const nodes=[...document.querySelectorAll(sel)].filter(el=>el.getClientRects().length);
    await document.fonts.ready;
    for (const el of nodes) el.getBoundingClientRect();
    await Promise.all(nodes.flatMap(el=>el.getAnimations()).filter(a=>a.effect.getTiming().iterations===1)
      .map(a=>a.finished.catch(()=>{})));
    return nodes.map(el=>{
      const {left,top,width,height}=el.getBoundingClientRect();
      const range=document.createRange();
      range.selectNodeContents(el.querySelector('span')||el);
      const text=range.getBoundingClientRect();
      return [left+scrollX,top+scrollY,width,height,text.left+text.width/2+scrollX,text.top+text.height/2+scrollY];
    });
  },selector);
  const matches=(a,b)=>a.length===b.length&&a.every((row,i)=>row.every((num,j)=>Math.abs(num-b[i][j])<.25));
  const compare=async (group,tag,index=1)=>{
    const button=page.locator(group).nth(index);
    await button.scrollIntoViewIfNeeded();
    const before=await state(group);
    const box=await button.boundingBox();
    await page.mouse.move(box.x+box.width/2,box.y+box.height/2);
    await page.mouse.down();
    const pressed=await state(group);
    await page.mouse.up();
    const after=await state(group);
    const label=tag+' '+group+' '+index;
    check(before.length>=2 && await button.getAttribute('aria-pressed')==='true','selected '+label);
    check(matches(before,pressed),'stable while pressed '+label+' '+JSON.stringify([before[index],pressed[index]]));
    check(matches(before,after),'stable after activation '+label+' '+JSON.stringify([before,after]));
  };
  await page.emulateMedia({reducedMotion:'no-preference'});
  try {
    for (const lang of ['zh','en']) {
      await page.goto(origin+(lang==='zh'?'/zh.html':'/index.html'));
      await page.waitForSelector('#graph .response');
      for (const [width,height] of [[1440,900],[920,800],[390,844],[320,690]]) {
        const tag=lang+' '+width;
        await page.setViewportSize({width,height});
        await page.evaluate(()=>window.scrollTo(0,0));
        for(const i of [1,2,3,0]) await compare('[data-mode]',tag,i);
        await page.locator('#blind-start').click();
        await compare('[data-sample]',tag,2);
        await page.locator('#exit-test').click();
        await compare('[data-shot]',tag,width===1440||width===390?1:0);
        await compare('[data-preset]',tag,width===1440||width===390?1:0);
      }
    }
  } finally { await page.emulateMedia({reducedMotion:'reduce'}); }
};
