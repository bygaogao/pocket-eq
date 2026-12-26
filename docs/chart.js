/* Log-frequency graph. The range input provides the same readout by touch,
 * pointer and keyboard. The path always includes true filter centers. */
'use strict';
class ToneChart {
  constructor(figure, description, number) {
    this.figure = figure;
    this.svg = figure.querySelector('svg');
    this.input = figure.querySelector('input');
    this.out = figure.querySelector('output');
    this.describe = description;
    this.format = number;
    const hide = () => {
      this.out.hidden = true;
      this.hair.setAttribute('visibility','hidden');
    };
    this.input.addEventListener('input',()=>this.read(this.input.valueAsNumber/1200,true));
    this.input.addEventListener('pointermove',e=>{
      if (e.pointerType !== 'mouse') return;
      const bounds=this.input.getBoundingClientRect();
      this.read((e.clientX-bounds.left)/bounds.width,true);
    });
    this.input.addEventListener('focus',()=>this.read(this.input.valueAsNumber/1200,true));
    this.input.addEventListener('blur',hide);
    this.input.addEventListener('click',event=>{
      if (!this.pick || this.selected<0 || !event.detail) return;
      const bounds=this.input.getBoundingClientRect();
      let closest=16,index=-1;
      this.model.profile.bands.forEach(([hz],i)=>{
        const gap=Math.abs(event.clientX-bounds.left-TonePeq.position(hz)*bounds.width);
        if (gap<closest) { index=i; closest=gap; }
      });
      if (index>=0) this.pick(index);
    });
    this.input.addEventListener('pointerleave',()=>{
      if (!this.input.matches(':focus-visible')) hide();
    });
    if ('ResizeObserver' in window) {
      this.observer = new ResizeObserver(()=>this.draw());
      this.observer.observe(figure);
    } else {
      window.addEventListener('resize',()=>this.draw());
    }
  }

  el(tag, attrs, content, root=this.svg) {
    const node=document.createElementNS('http://www.w3.org/2000/svg',tag);
    for (const [key,value] of Object.entries(attrs)) node.setAttribute(key,value);
    if (content!==undefined) node.textContent=content;
    root.append(node);
    return node;
  }

  set(model,comparison=null,selected=-1) {
    this.model=model;
    this.comparison=comparison;
    this.selected=selected;
    this.figure.querySelector('figcaption').textContent=this.describe(model);
    this.draw();
  }

  draw() {
    if (!this.model) return;
    const w=this.figure.clientWidth, h=this.figure.clientHeight;
    if (w<90 || h<50) return;
    const { model,svg }=this;
    const left=34, top=10, right=w-14, bottom=h-23;
    const peak=Math.max(model.peak,this.comparison?.peak??model.peak);
    const trough=Math.min(model.trough,this.comparison?.trough??model.trough);
    const span=Math.max(3,peak)-Math.min(-12,trough);
    const step=span>140?48:span>65?24:span>36?12:span>18?6:3;
    const high=Math.ceil(Math.max(0,peak)/step)*step;
    const low=Math.floor(Math.min(-12,trough)/step)*step;
    const x=f=>left+TonePeq.position(f)*(right-left);
    const y=g=>top+(bottom-top)*(high-g)/(high-low);
    this.left=left;
    this.width=right-left;
    svg.replaceChildren();
    svg.setAttribute('viewBox','0 0 '+w+' '+h);
    const defs=this.el('defs',{});
    const fill=this.el('linearGradient',{id:'shading',x1:0,x2:0,y1:0,y2:1},undefined,defs);
    for (const [offset,alpha] of [[0,.20],[1,.015]]) {
      this.el('stop',{offset,'stop-color':'var(--tint)','stop-opacity':alpha},undefined,fill);
    }
    const frequencies=w<400 ? [20,100,500,2000,10000,20000] : [20,50,100,200,500,1000,2000,5000,10000,20000];
    for (const f of frequencies) {
      const pos=Math.round(x(f))+.5;
      this.el('line',{x1:pos,x2:pos,y1:top,y2:bottom,class:'grid'});
      this.el('text',{x:pos,y:bottom+18,'text-anchor':'middle',class:'tick'},f<1000?f:f/1000+'k');
    }
    for (let db=low;db<=high;db+=step) {
      const pos=Math.round(y(db))+.5;
      this.el('line',{x1:left,x2:right,y1:pos,y2:pos,class:db===0?'zero':'grid'});
      this.el('text',{x:left-8,y:pos+3.6,'text-anchor':'end',class:'tick'},db>0?'+'+db:String(db).replace('-','−'));
    }
    const samples=Math.max(240,Math.min(1280,Math.round(w*1.5)));
    const path=curve=>'M'+curve.trace(samples).map(([f,g])=>x(f).toFixed(2)+','+y(g).toFixed(2)).join('L');
    const line=path(model);
    this.el('path',{d:line+'L'+right+','+bottom+'L'+left+','+bottom+'Z',fill:'url(#shading)'});
    if (this.comparison) this.el('path',{class:'reference',d:path(this.comparison)});
    this.el('path',{class:'response',d:line});
    for (const [i,[f]] of model.profile.bands.entries()) {
      const active=i===this.selected;
      this.el('circle',{cx:x(f),cy:y(model.at(f)),r:active?6:4,class:active?'marker selected-marker':'marker'});
    }
    this.hair=this.el('line',{class:'hair',y1:top,y2:bottom,visibility:'hidden'});
    this.read(this.input.valueAsNumber/1200,this.input.matches(':focus-visible'));
  }

  read(pos,show) {
    if (!this.hair || !Number.isFinite(pos)) return;
    const index=Math.round(Math.max(0,Math.min(1,pos))*1200);
    this.input.value=index;
    const hz=TonePeq.frequency(index/1200);
    const value=Math.round(hz)+' Hz   '+this.format(this.model.at(hz),2)+' dB';
    this.input.setAttribute('aria-valuetext',value);
    this.out.hidden=!show;
    this.hair.setAttribute('visibility',show?'visible':'hidden');
    if (!show) return;
    this.out.textContent=value;
    const x=this.left + this.width*index/1200;
    this.hair.setAttribute('x1',x);
    this.hair.setAttribute('x2',x);
    this.out.style.left=Math.max(0,Math.min(this.figure.clientWidth-this.out.offsetWidth,x-this.out.offsetWidth/2))+'px';
  }
}
