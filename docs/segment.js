/* A–B markers follow consecutive plays of the same audio file. */
'use strict';
class ToneSegment {
  constructor(media,control,stamp,lang,changed) {
    this.media=media;
    this.control=control;
    this.stamp=stamp;
    this.t=lang;
    this.changed=changed;
    this.a=null;
    this.b=null;
    this.timer=0;
    this.render();
    control.addEventListener('click',()=>this.mark());
    media.addEventListener('pause',()=>clearTimeout(this.timer));
    for (const event of ['playing','seeked','timeupdate']) {
      media.addEventListener(event,()=>this.check());
    }
  }

  render() {
    const t=this.t;
    const armed=this.a!==null, active=this.b!==null;
    const name=!armed?t('选段循环','Loop'):!active?t('设终点','Set end'):t('取消循环','Loop off');
    const hint=!armed?t('标记循环起点','Mark loop start'):!active?
      t('从 ','Start at ')+this.stamp(this.a)+t(' 开始，点击标记终点，Esc 取消',' · Click to mark the end or Esc to cancel'):
      this.stamp(this.a)+' – '+this.stamp(this.b);
    this.control.querySelector('span').textContent=name;
    this.control.title=hint;
    this.control.setAttribute('aria-label',name+' · '+hint);
    this.control.setAttribute('aria-pressed',!armed?'false':active?'true':'mixed');
  }

  mark() {
    const media=this.media;
    if (!Number.isFinite(media.duration) || media.duration<.5) return;
    if (this.b!==null) { this.reset(); return; }
    if (this.a===null) {
      this.a=media.currentTime;
    } else {
      const end=media.currentTime;
      if (Math.abs(end-this.a)<.5) {
        this.changed(this.t('拖动进度条，两点至少间隔半秒。','Move the playhead at least half a second from the first marker.'));
        return;
      }
      this.b=Math.max(this.a,end);
      this.a=Math.min(this.a,end);
      media.currentTime=this.a;
    }
    this.render();
    this.changed();
    this.check();
  }

  reset() {
    clearTimeout(this.timer);
    this.a=this.b=null;
    this.render();
    this.changed();
  }

  check() {
    clearTimeout(this.timer);
    const media=this.media;
    if (this.b===null || media.paused || media.seeking || media.readyState<2) return;
    const time=media.currentTime;
    if (time>=this.b-.008 || time<this.a-.05) {
      media.currentTime=this.a;
      return;
    }
    // Recheck against the media clock in case decoding stalled. This loop
    // also runs with reduced motion, independently of the visual animation.
    this.timer=setTimeout(()=>this.check(),Math.max(20,(this.b-time)*1000-5));
  }

  clamp(time) {
    return this.b===null ? time : Math.max(this.a,Math.min(time,this.b-.02));
  }

  draw(ctx,width,height,duration,color) {
    if (this.a===null || !duration) return;
    const x=width*this.a/duration;
    ctx.save();
    ctx.fillStyle=color;
    ctx.fillRect(x,0,2,height);
    if (this.b!==null) {
      const end=width*this.b/duration;
      ctx.fillRect(end-2,0,2,height);
      ctx.globalAlpha=.15;
      ctx.fillRect(x,0,end-x,height);
    }
    ctx.restore();
  }
}
