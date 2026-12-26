/* Five short A/B/X trials. The choice of X stays fixed until a judgment.
 * The score describes this run only. No files or answers leave the page. */
'use strict';
class ToneBlind {
  constructor(a,b,random=Math.random) {
    this.pair={A:a,B:b};
    this.random=random;
    this.answers=[];
    this.match=false;
    this.next();
  }

  get done() { return this.answers.length===5; }
  get score() { return this.answers.filter(item=>item.choice===item.answer).length; }
  get active() { return this.pair[this.sample==='X'?this.secret:this.sample]; }

  next() {
    this.sample='A';
    this.heard=false;
    if (!this.done) this.secret=this.random()<.5?'A':'B';
  }

  choose(sample) {
    if (!this.done && ['A','B','X'].includes(sample)) this.sample=sample;
    return this.active;
  }

  hear() {
    if (this.sample==='X' && !this.done) this.heard=true;
  }

  answer(choice) {
    if (!this.heard || this.done || !['A','B'].includes(choice)) return false;
    this.answers.push({choice,answer:this.secret});
    this.next();
    return true;
  }
}
if (typeof module !== 'undefined') module.exports=ToneBlind;

class ToneTrialView {
  constructor(root,localize,getPair,update,audioTime) {
    this.root=root;
    this.t=localize;
    this.getPair=getPair;
    this.update=update;
    this.audioTime=audioTime;
    this.started=null;
    this.timer=0;
    this.panel=root.querySelector('#blind');
    this.regular=root.querySelector('#controls');
    window.addEventListener('resize',()=>{
      if (!this.session) return;
      this.regular.hidden=false;
      this.panel.style.minHeight=this.regular.offsetHeight+'px';
      this.regular.hidden=true;
    });
    this.session=null;
    const find=id=>root.querySelector('#'+id);
    this.start=find('blind-start');
    this.again=find('replay-test');
    this.result=find('results');
    this.align=find('same-preamp');
    this.start.addEventListener('click',()=>this.begin());
    this.again.addEventListener('click',()=>this.begin());
    find('exit-test').addEventListener('click',()=>this.exit());
    this.samples=[...root.querySelectorAll('[data-sample]')];
    this.samples.forEach(b=>b.addEventListener('click',()=>this.listen(b.dataset.sample)));
    this.align.addEventListener('click',()=>{
      if (!this.session || this.session.answers.length) return;
      this.session.match=!this.session.match;
      this.session.heard=false;
      this.started=null;
      this.display();
    });
    this.answers=[find('answer-A'),find('answer-B')];
    this.answers.forEach((button,i)=>button.addEventListener('click',()=>{
      if (!this.session?.answer(i?'B':'A')) return;
      this.display();
      if (this.session.done) this.again.focus();
      else this.samples[0].focus();
    }));
  }

  begin() {
    const {a,b,labels}=this.getPair();
    if (!this.session) this.panel.style.minHeight=this.regular.offsetHeight+'px';
    this.session=new ToneBlind(a,b);
    this.started=null;
    for (const [i,label] of labels.entries()) {
      const caption=this.samples[i].querySelector('span');
      caption.textContent=label;
      caption.title=label;
    }
    this.regular.hidden=true;
    this.panel.hidden=false;
    this.root.dataset.setting='blind';
    this.display();
    this.samples[0].focus();
  }

  exit() {
    if (!this.session) return;
    clearTimeout(this.timer);
    this.session=null;
    this.panel.hidden=true;
    this.regular.hidden=false;
    this.update(null);
    this.start.focus({preventScroll:true});
  }

  listen(sample) {
    if (!this.session || this.session.done) return;
    this.session.choose(sample);
    this.display();
    this.samples.find(element=>element.dataset.sample===sample).focus({preventScroll:true});
  }

  heard() {
    clearTimeout(this.timer);
    if (!this.session) return;
    // A click itself produces no audio. Wait for the rendering clock to
    // advance past the fade while X is playing and the player is unmuted.
    const now=this.audioTime();
    if (now===null || this.session.heard || this.session.done || this.session.sample!=='X') {
      this.started=null;
    } else {
      if (this.started===null) this.started=now;
      const remaining=.2-(now-this.started);
      if (remaining<=0) this.session.hear();
      else this.timer=setTimeout(()=>this.heard(),Math.max(25,Math.ceil(remaining*1000)));
    }
    for (const b of this.answers) b.disabled=!this.session.heard;
  }

  display() {
    const trial=this.session;
    if (!trial) return;
    const find=id=>this.root.querySelector('#'+id);
    const t=this.t;
    this.update(trial);
    find('side').textContent=trial.done?'–':trial.sample;
    find('label-mode').textContent='ABX';
    find('trial').textContent=trial.done?'ABX':('ABX  ·  '+(trial.answers.length+1)+' / 5');
    this.samples.forEach(button=>button.setAttribute('aria-pressed',String(button.dataset.sample===trial.sample)));
    this.align.setAttribute('aria-pressed',String(trial.match));
    this.align.disabled=trial.answers.length>0;
    find('blind-round').hidden=trial.done;
    this.result.hidden=!trial.done;
    if (!trial.done) { this.heard(); return; }
    find('score').textContent=t('答对 ','Score  ')+trial.score+' / 5';
    this.result.querySelector('ol').replaceChildren(...trial.answers.map((item,index)=>{
      const row=document.createElement('li');
      const ok=item.choice===item.answer;
      row.textContent=(ok?'✓ ':'× ')+item.answer;
      row.classList.toggle('miss',!ok);
      const info=t('第 '+(index+1)+' 轮，选择 '+item.choice+'，答案 '+item.answer,
        'Trial '+(index+1)+'. Chose '+item.choice+'. Answer '+item.answer+'.');
      row.title=info;
      row.setAttribute('aria-label',info);
      return row;
    }));
  }
}
