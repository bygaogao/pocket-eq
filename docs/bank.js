/* One audio source, four parallel paths. Crossfades keep the same playhead. */
'use strict';
class ToneBank {
  constructor(context, source, destination, models, current, volume) {
    this.context = context;
    this.source = source;
    this.index = current;
    this.retired = new Map();
    this.master = context.createGain();
    this.master.gain.value = volume;
    this.paths = [];
    try {
      models.forEach((model,index) => this.paths.push(this.build(model,index === current)));
      this.master.connect(destination);
    } catch (error) {
      this.dispose();
      throw error;
    }
  }

  build(model, active) {
    const ctx = this.context;
    if (model.rate !== ctx.sampleRate) throw new RangeError('rate');
    const entry = ctx.createGain();
    entry.gain.value = 10 ** ((model.profile.gain + model.pad) / 20);
    const nodes = [entry];
    for (const row of model.rows) {
      const filter = ctx.createIIRFilter(row.slice(0,3),row.slice(3));
      nodes[nodes.length - 1].connect(filter);
      nodes.push(filter);
    }
    const fader = ctx.createGain();
    fader.gain.value = active ? 1 : 0;
    nodes[nodes.length-1].connect(fader);
    nodes.push(fader);
    fader.connect(this.master);
    this.source.connect(entry);
    return { nodes, fader, preamp:entry.gain.value };
  }

  remove(path) {
    this.source.disconnect(path.nodes[0]);
    path.nodes.forEach(node => node.disconnect());
  }

  smooth(param, value) {
    const now = this.context.currentTime;
    // Exponential approaches restart from the instantaneous value so quick
    // repeated A/B switches do not reset the level mid-transition.
    param.setTargetAtTime(value, now, 0.012);
  }

  select(index) {
    if (index === this.index) return;
    if (!this.paths[index]) throw new RangeError('slot');
    this.smooth(this.paths[this.index].fader.gain,0);
    this.smooth(this.paths[index].fader.gain,1);
    this.index = index;
  }

  replace(index, model) {
    if (index < 0 || index > 2 || !Number.isInteger(index)) throw new RangeError('slot');
    const previous = this.paths[index];
    const next = this.build(model,false);
    this.paths[index] = next;
    if (index !== this.index) {
      this.remove(previous);
      return;
    }
    this.smooth(previous.fader.gain,0);
    this.smooth(next.fader.gain,1);
    const timer = setTimeout(() => {
      this.remove(previous);
      this.retired.delete(previous);
    },180);
    this.retired.set(previous,timer);
  }

  setVolume(value) {
    if (!(value>=0 && value<=1)) throw new RangeError('volume');
    this.smooth(this.master.gain,value);
  }

  match(a,b) {
    const common=a===undefined?null:Math.min(this.paths[a].preamp,this.paths[b].preamp);
    this.paths.forEach((path,i)=>{
      const target=common!==null && (i===a || i===b)?common:path.preamp;
      if (path.target===target) return;
      path.target=target;
      this.smooth(path.nodes[0].gain,target);
    });
  }

  dispose() {
    this.retired.forEach((timer,path) => {
      clearTimeout(timer);
      this.remove(path);
    });
    this.retired.clear();
    this.paths.forEach(path=>this.remove(path));
    this.paths.length=0;
    this.master.disconnect();
  }
}
