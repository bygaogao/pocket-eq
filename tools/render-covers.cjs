'use strict';
// Typeset the release covers around the live record component and actual
// offscreen WPF panels. No external services, recordings or user data.
const fs=require('node:fs');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright-core');
const args=Object.fromEntries(process.argv.slice(2).map(arg=>{
  const [k,...rest]=arg.replace(/^--/,'').split('=');
  return [k,rest.length?rest.join('='):true];
}));
const root=path.resolve(__dirname,'..'), docs=path.join(root,'docs');
const output=path.resolve(args.out||path.join(root,'Build/Artwork'));
fs.mkdirSync(output,{recursive:true});
const executablePath=args.browser||process.env.TONEDECK_BROWSER||
  path.join(process.env['ProgramFiles(x86)']||'C:\\Program Files (x86)','Microsoft/Edge/Application/msedge.exe');

const style=`
html,body {margin:0;overflow:hidden;width:100%;height:100%;background:#f7f2e8}
body {display:grid;place-items:center;color:#201a16;
  background-image:linear-gradient(130deg,#fffaf0 0%,#f6efe3 54%,#eee0cd 100%)}
.artwork {position:relative;width:1200px;height:630px;--tint:#c83c19;--label:#60cbb9;isolation:isolate}
.artwork::before {position:absolute;inset:-120px;content:"";pointer-events:none;opacity:.14;
  background:repeating-linear-gradient(to bottom,#a6907800 0px 3px,#aa917225 3px 4px)}
.artwork .deck {position:absolute;width:790px;left:335px;top:-28px;transform:rotate(-10deg)}
.artwork .arm {transform:rotate(26deg)}
.artwork .label,.artwork .record {animation:none!important}
.artwork .lamp {background:#ff5026;box-shadow:0 0 12px #e44814a0,inset 0 .8px 2px #742613}
.sleeve .deck::before,.sleeve .deck :is(.arm,.lamp,.plinth) {display:none}
.sleeve .record {box-shadow:inset 0 0 0 1.5px #ffffff20,0 3px 4px #0005,3px 24px 31px #392a1638}
.mark {width:96px}
.typography {position:absolute;left:60px;top:83px;margin:0}
.brand-cn {font:900 93px/1.22 "Microsoft YaHei UI",sans-serif;letter-spacing:.005em;margin-top:27px}
.brand-en {font:850 65px/1 "DM Sans",sans-serif;letter-spacing:-.04em;color:#cb3718;margin-top:5px}
.panel,.strip {position:absolute;filter:drop-shadow(0 7px 8px #2b1e111a) drop-shadow(1px 20px 24px #2b1e1130)}
.panel {width:384px;left:772px;top:135px}
.strip {width:302px;left:51px;top:457px}
.full .typography {left:75px;top:44px}
.full .mark {position:absolute;width:118px;top:6px;left:-6px}
.full .brand-cn {font-size:60px;margin:0 0 0 128px}
.full .brand-en {font-size:43px;margin:1px 0 0 128px}
.full .deck {left:526px;top:52px;width:623px;transform:none}
.full .panel {left:65px;top:193px;width:413px}
.full .strip {display:none}
`;

async function main(){
  const browser=await chromium.launch({executablePath,chromiumSandbox:true,headless:true,args:['--mute-audio','--disable-background-networking','--disable-sync']});
  try {
    const page=await browser.newPage({viewport:{width:1200,height:630},reducedMotion:'reduce'});
    const local=pathToFileURL(docs+path.sep).href;
    await page.route('**/*',route=>route.request().url().startsWith(local)?route.continue():route.abort());
    for(const lang of ['zh','en']) {
      await page.setViewportSize({width:1200,height:630});
      await page.goto(pathToFileURL(path.join(docs,lang==='zh'?'zh.html':'index.html')).href);
      await page.addStyleTag({content:style});
      await page.evaluate(async lang=>{
        const deck=document.getElementById('deck').cloneNode(true);
        const frame=document.createElement('div');
        frame.className='artwork';
        frame.innerHTML='<div class="typography"><img class="mark" alt="" src="assets/images/mark.svg"><div class="brand-cn">音色盘</div><div class="brand-en">ToneDeck</div></div>'+
          '<img class="panel" alt="" src="assets/images/active-'+lang+'.png"><img class="strip" alt="" src="assets/images/mini-'+lang+'.png">';
        deck.querySelector('#label-mode').textContent='LIVE';
        deck.querySelector('#side').textContent='02';
        frame.insertBefore(deck,frame.firstChild);
        document.body.replaceChildren(frame);
        await Promise.all([...document.images].map(img=>img.decode()));
        await document.fonts.ready;
      },lang);
      const render=async (variant,name)=>{
        await page.locator('.artwork').evaluate((el,v)=>el.className='artwork '+v,variant);
        await page.evaluate(()=>document.fonts.ready);
        await page.screenshot({path:path.join(output,name),animations:'disabled'});
        console.log(name);
      };
      await render('sleeve','share-'+lang+'.png');
      await page.setViewportSize({width:1280,height:640});
      if (lang==='en') await render('sleeve','social.png');
      else await render('full','tonedeck.png');
    }
  }finally{await browser.close();}
}
main().catch(err=>{console.error(err);process.exitCode=1;});
