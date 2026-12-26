/* In-memory gain edits for one audition slot. The original input and the
 * inactive filters stay intact. One slider gesture is one history entry. */
'use strict';
class ToneFine {
  constructor(file) {
    this.initial=this.current=file;
    this.exported=null;
    this.index=0;
    this.past=[];
    this.future=[];
    this.start=null;
  }

  get value() { return this.index<0 ? this.current.gain : this.current.bands[this.index][1]; }
  get min() { return this.index<0 ? -30 : -12; }
  get max() { return 12; }
  get modified() { return !this.same(this.initial); }
  get unexported() { return this.modified && (!this.exported || !this.same(this.exported)); }
  get moving() { return !!this.start && !this.same(this.start.file); }
  get undoable() { return this.past.length>0 || this.moving; }
  get redoable() { return this.future.length>0 && !this.moving; }

  rememberExport() {
    if (this.modified) this.exported=this.current;
  }

  same(other) {
    return this.current.gain===other.gain &&
      this.current.bands.every((band,i)=>band[1]===other.bands[i][1]);
  }

  select(index) {
    if (!Number.isInteger(index) || index< -1 || index>=this.current.bands.length) throw new RangeError('band');
    this.end();
    this.index=index;
  }

  begin() {
    if (!this.start) this.start={index:this.index,file:this.current};
  }

  end() {
    if (this.moving) {
      this.past.push(this.start);
      if (this.past.length>64) this.past.shift();
      this.future.length=0;
    }
    this.start=null;
  }

  set(value) {
    if (!Number.isFinite(value)) throw new RangeError('gain');
    const db=+Math.max(this.min,Math.min(this.max,value)).toFixed(8);
    if (db===this.value) return;
    const single=!this.start;
    this.begin();
    if (this.index<0) this.current={...this.current,gain:db};
    else {
      const bands=this.current.bands.slice();
      const band=bands[this.index].slice();
      band[1]=db;
      bands[this.index]=band;
      this.current={...this.current,bands};
    }
    if (single) this.end();
  }

  step(amount) {
    this.end();
    this.set(this.value+amount);
  }

  reset() {
    this.end();
    this.begin();
    this.current=this.initial;
    this.end();
  }

  travel(from,to) {
    this.end();
    if (!from.length) return;
    const entry=from.pop();
    to.push({index:entry.index,file:this.current});
    this.index=entry.index;
    this.current=entry.file;
  }

  undo() { this.travel(this.past,this.future); }
  redo() { this.travel(this.future,this.past); }
}
if (typeof module!=='undefined') module.exports=ToneFine;

class ToneFineView {
  constructor(root,t,signed,open,refresh) {
    this.root=root;
    this.t=t;
    this.signed=signed;
    this.refresh=refresh;
    this.slots=[];
    this.guarding=false;
    this.beforeLeave=event=>{
      event.preventDefault();
      event.returnValue=true;
    };
    this.pending=null;
    this.doc=null;
    this.original=false;
    this.frame=0;
    const find=id=>root.querySelector('#'+id);
    this.toggle=find('fine-toggle');
    this.panel=find('fine');
    this.tools=find('fine-tools');
    this.band=find('fine-band');
    this.range=find('fine-gain');
    this.number=find('fine-db');
    this.source=find('fine-reference');
    this.undo=find('fine-undo');
    this.redo=find('fine-redo');
    this.reset=find('fine-reset');
    this.margin=find('fine-margin');
    this.plus=find('fine-plus');
    this.minus=find('fine-minus');
    this.save=find('fine-export');
    this.warning=find('replace-confirm');
    this.keep=find('replace-keep');
    this.modes=[...root.querySelectorAll('[data-mode]')];
    this.toggle.addEventListener('click',()=>{
      if (this.active) this.close();
      else this.begin(open());
    });
    this.band.addEventListener('change',()=>this.pick(+this.band.value));
    this.undo.addEventListener('click',()=>this.change(doc=>doc.undo()));
    this.redo.addEventListener('click',()=>this.change(doc=>doc.redo()));
    this.plus.addEventListener('click',()=>this.change(doc=>doc.step(.5)));
    this.minus.addEventListener('click',()=>this.change(doc=>doc.step(-.5)));
    this.reset.addEventListener('click',()=>this.change(doc=>doc.reset()));
    this.source.addEventListener('click',()=>this.compare());
    this.margin.addEventListener('click',()=>this.change(doc=>{
      doc.select(-1);
      doc.set(this.target);
    }));
    this.save.addEventListener('click',()=>this.download());
    this.range.addEventListener('pointerdown',()=>this.doc?.begin());
    this.range.addEventListener('keydown',event=>{
      if (['ArrowUp','ArrowDown','ArrowRight','ArrowLeft','Home','End','PageUp','PageDown'].includes(event.key))
        this.doc?.begin();
    });
    this.range.addEventListener('input',()=>{
      if (!this.active || this.original) return;
      this.doc.set(this.range.valueAsNumber);
      this.guardChanges();
      if (!this.frame) this.frame=requestAnimationFrame(()=>this.present());
    });
    for (const event of ['pointerup','pointercancel','lostpointercapture','keyup','blur']) {
      this.range.addEventListener(event,()=>{
        if (!this.doc) return;
        this.doc.end();
        if (this.frame) this.present();
      });
    }
    this.keep.addEventListener('click',()=>this.cancel(true));
    find('replace-allow').addEventListener('click',()=>{
      const action=this.pending;
      this.cancel();
      if (action) action();
      this.toggle.focus({preventScroll:true});
    });
  }

  get active() { return this.doc!==null; }
  get index() { return this.doc?.index??-1; }

  // Attach only while a slot has unexported edits. Comparing with the original
  // and closing Tune both leave those edits in the tab.
  guardChanges() {
    const needed=this.slots.some(doc=>doc?.unexported);
    if (needed===this.guarding) return;
    this.guarding=needed;
    if (needed) window.addEventListener('beforeunload',this.beforeLeave);
    else window.removeEventListener('beforeunload',this.beforeLeave);
  }

  // Invalid files never reach this step. Confirm only when a valid replacement
  // would discard work, and forget the pending action on any slot change.
  replace(slot,action) {
    this.cancel();
    const apply=()=>{
      this.slots[slot]=null;
      action();
    };
    if (!this.slots[slot]?.unexported) return apply();
    this.pending=apply;
    this.warning.hidden=false;
    this.keep.focus();
  }

  cancel(focus=false) {
    this.pending=null;
    this.warning.hidden=true;
    if (focus) this.toggle.focus({preventScroll:true});
  }

  begin({slot,profile}) {
    if (slot===3) return;
    this.cancel();
    this.doc=this.slots[slot]||(this.slots[slot]=new ToneFine(profile));
    this.original=false;
    this.baseline=null;
    const preamp=new Option(this.t('前级','Preamp'),'-1');
    this.band.replaceChildren(preamp,...profile.bands.map(([hz,,q,kind='PK',number],index)=>{
      const id=String(number??index+1).padStart(2,'0');
      const option=new Option(id+' · '+hz+' Hz',String(index));
      option.title=kind+' · '+hz+' Hz · Q '+q;
      return option;
    }));
    this.present();
    this.band.focus({preventScroll:true});
  }

  close() {
    if (!this.active) return;
    this.doc.end();
    const profile=this.doc.current;
    this.doc=this.baseline=null;
    this.original=false;
    cancelAnimationFrame(this.frame);
    this.frame=0;
    this.refresh(profile);
    this.toggle.focus({preventScroll:true});
  }

  pick(index) {
    if (!this.active || this.original) return;
    this.doc.select(index);
    this.present();
  }

  compare() {
    if (!this.doc?.modified) return;
    this.doc.end();
    this.original=!this.original;
    this.present();
  }

  change(edit) {
    if (!this.active || this.original) return;
    edit(this.doc);
    this.present();
  }

  present() {
    cancelAnimationFrame(this.frame);
    this.frame=0;
    if (this.active) this.refresh(this.original?this.doc.initial:this.doc.current);
  }

  shortcut(event) {
    if (event.altKey || event.isComposing) return false;
    if (event.key==='Escape' && this.pending) {
      this.cancel(true);
      return true;
    }
    if (!this.active) return false;
    if (event.key==='Escape') { this.close(); return true; }
    if (event.target!==document.body && !this.root.contains(event.target)) return false;
    if (event.target.isContentEditable || event.target.matches('textarea,input[type=text]')) return false;
    if (event.key==='Backspace' && !event.ctrlKey && !event.metaKey) {
      if (!event.repeat) this.compare();
      return true;
    }
    if (!event.ctrlKey && !event.metaKey) return false;
    const key=event.key.toLowerCase();
    if (key==='s' && !event.shiftKey) {
      if (!event.repeat && !this.original) this.download();
    }
    else if (key==='z' && !event.shiftKey) this.change(doc=>doc.undo());
    else if (key==='y' || (key==='z' && event.shiftKey)) this.change(doc=>doc.redo());
    else return false;
    return true;
  }

  draw(slot,model) {
    this.guardChanges();
    const active=this.active, t=this.t;
    this.toggle.hidden=slot===3;
    this.toggle.setAttribute('aria-expanded',String(active));
    this.toggle.querySelector('span').textContent=active?t('完成','Done'):t('微调','Tune');
    this.panel.hidden=this.tools.hidden=!active;
    this.root.classList.toggle('tuning',active);
    this.root.querySelector('.presets').hidden=active;
    this.root.querySelector('.compare-tools').hidden=active;
    this.modes.forEach((button,i)=>{
      const modified=!!this.slots[i]?.modified;
      button.classList.toggle('modified',modified);
      if (modified) button.setAttribute('aria-label',button.querySelector('span').textContent+t('，已微调',', edited'));
      else button.removeAttribute('aria-label');
    });
    if (!active) return null;
    const doc=this.doc;
    this.source.disabled=!doc.modified;
    this.source.setAttribute('aria-pressed',String(this.original));
    this.source.querySelector('span').textContent=this.original?t('听微调','Edited'):t('听原稿','Original');
    this.band.value=String(doc.index);
    this.band.title=this.band.selectedOptions[0].title;
    this.band.classList.toggle('long-frequency',this.band.selectedOptions[0].text.length>13);
    const db=doc.index<0 ? model.profile.gain : model.profile.bands[doc.index][1];
    const precision=Math.max(1,db.toFixed(8).replace(/0+$/,'').split('.')[1].length);
    const value=this.signed(db,precision)+' dB';
    this.number.textContent=value;
    this.number.classList.toggle('precise',value.length>10);
    this.range.min=doc.min;
    this.range.max=doc.max;
    this.range.value=String(db);
    this.range.setAttribute('aria-valuetext',value);
    this.range.style.setProperty('--level',((db-doc.min)/(doc.max-doc.min)*100)+'%');
    this.range.setAttribute('aria-label',this.band.selectedOptions[0].text+' · '+t('增益','Gain'));
    this.plus.disabled=this.original || db>=doc.max;
    this.minus.disabled=this.original || db<=doc.min;
    this.range.disabled=this.band.disabled=this.save.disabled=this.original;
    this.undo.disabled=this.original || !doc.undoable;
    this.redo.disabled=this.original || !doc.redoable;
    this.reset.disabled=this.original || !doc.modified;
    this.target=model.suggested;
    const possible=model.canReserve;
    this.margin.disabled=this.original || !possible || this.target>=model.profile.gain;
    this.margin.textContent=possible?t('预留 1 dB','Reserve 1 dB'):t('前级不足','Reduce gain');
    this.margin.title=!possible?t('请先降低频段增益','Lower the band gains first'):
      this.target>=model.profile.gain?t('前级无需降低','No reduction needed'):
      t('将前级调至 ','Set preamp to ')+this.signed(this.target)+' dB';
    if (this.original || !doc.modified) return null;
    if (!this.baseline || this.baseline.rate!==model.rate) this.baseline=TonePeq.analyze(doc.initial,model.rate);
    return this.baseline;
  }

  download() {
    if (!this.active || this.original) return;
    this.doc.end();
    const preset=this.doc.current;
    const text=TonePeq.toText(preset);
    const link=document.createElement('a');
    const name=Array.from(preset.title.replace(/[<>:"/\\|?*\x00-\x1f]/g,' ')).slice(0,48).join('').trim();
    link.download='ToneDeck-'+name+(this.doc.modified?this.t('-微调','-Edited'):'')+'.txt';
    link.href=URL.createObjectURL(new Blob([text],{type:'text/plain;charset=utf-8'}));
    document.body.append(link);
    link.click();
    link.remove();
    // The browser controls the final save dialog. This records only the
    // requested export, without persisting settings or audio in storage.
    this.doc.rememberExport();
    this.guardChanges();
    setTimeout(()=>URL.revokeObjectURL(link.href),1500);
  }
}
