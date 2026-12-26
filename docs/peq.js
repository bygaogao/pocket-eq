/* PEQ text, frequency response and coefficients shared by the graph and Web Audio.
 * Numerical reference and conventions in src/Response.cs. No DOM or file access. */
'use strict';
const TonePeq = (() => {
  const number = '([-+]?(?:[0-9]{1,6}(?:\\.[0-9]{1,8})?|\\.[0-9]{1,8}))';
  const level = new RegExp('^Preamp\\s*:\\s*' + number + '\\s*dB$', 'i');
  const band = new RegExp('^Filter\\s+([1-9]|10)\\s*:\\s*(ON|OFF)\\s+(PK|LSC|HSC)\\s+Fc\\s+' +
    number + '\\s*Hz\\s+Gain\\s+' + number + '\\s*dB\\s+Q\\s+' + number + '$', 'i');

  function check(condition, code) {
    if (!condition) throw new RangeError(code);
  }

  function parse(text) {
    check(typeof text === 'string' && text.length <= 32768, 'size');
    const seen = new Set();
    const bands = [], inactive = [];
    let gain;
    for (const row of text.split('\n')) {
      const line = row.trim();
      if (!line) continue;
      check(line.length <= 256, 'format');
      const header = level.exec(line);
      if (header) {
        check(gain === undefined, 'format');
        gain = Number(header[1]);
        check(gain >= -30 && gain <= 12, 'preamp');
        continue;
      }
      const fields = band.exec(line);
      check(fields, 'format');
      const [,slot,state,type,hz,db,q] = fields;
      check(!seen.has(slot), 'duplicate');
      seen.add(slot);
      check(+hz >= 20 && +hz <= 20000 && Math.abs(+db) <= 12 && +q >= .1 && +q <= 20, 'bounds');
      const target = state.toUpperCase() === 'ON' ? bands : inactive;
      target.push([+hz,+db,+q,type.toUpperCase(),+slot]);
    }
    check(gain !== undefined && bands.length, 'empty');
    const bySlot=(a,b) => a[4]-b[4];
    return { gain, bands: bands.sort(bySlot), inactive: inactive.sort(bySlot) };
  }

  // This is the same ten-slot representation as PeqFile.ToText. Inactive
  // filters are still part of a document, even though they do not affect DSP.
  function toText(profile) {
    const format=(value,db=false)=>{
      check(Number.isFinite(value) && +value.toFixed(8)===value,'format');
      const number=value.toFixed(8).replace(/0+$/,'').replace(/\.$/,'');
      return db && !number.includes('.') ? number+'.0' : number;
    };
    const filters=new Map();
    function include(input,state) {
      input.forEach(([hz,gain,q,kind='PK',slot],index)=>{
        if (slot===undefined) slot=index+1;
        check(Number.isInteger(slot) && slot>=1 && slot<=10 && /^(?:PK|LSC|HSC)$/.test(kind),'format');
        check(!filters.has(slot),'duplicate');
        filters.set(slot,state+' '+kind+' Fc '+format(hz)+' Hz Gain '+format(gain,true)+' dB Q '+format(q));
      });
    }
    include(profile.bands,'ON');
    include(profile.inactive||[],'OFF');
    const lines=['Preamp: '+format(profile.gain,true)+' dB'];
    for (let n=1;n<=10;n++) {
      const detail=filters.get(n)||'OFF PK Fc 632 Hz Gain 0.0 dB Q 0.707';
      lines.push('Filter '+n+': '+detail);
    }
    const text=lines.join('\r\n')+'\r\n';
    parse(text);
    return text;
  }

  // RBJ, https://www.w3.org/TR/audio-eq-cookbook/ . Use Q for all three
  // families so a shelving filter retains the file's specified slope.
  function coefficients([hz,db,q,kind = 'PK'], rate) {
    const a = 10 ** (db / 40);
    const w = 2 * Math.PI * hz / rate;
    const c = Math.cos(w);
    const alpha = Math.sin(w) / (2 * q);
    const v = a + 1;
    const u = a - 1;
    const r = 2 * Math.sqrt(a) * alpha;
    if (kind === 'LSC') return [
      a*(v-u*c+r), 2*a*(u-v*c), a*(v-u*c-r),
      v+u*c+r, -2*(u+v*c), v+u*c-r
    ];
    if (kind === 'HSC') return [
      a*(v+u*c+r), -2*a*(u+v*c), a*(v+u*c-r),
      v-u*c+r, 2*(u-v*c), v-u*c-r
    ];
    check(kind === 'PK', 'format');
    return [1+alpha*a,-2*c,1-alpha*a,1+alpha/a,-2*c,1-alpha/a];
  }

  function power(row, offset, c, s) {
    const x = (row[offset]+row[offset+2])*c + row[offset+1];
    const y = (row[offset]-row[offset+2])*s;
    return Math.max(1e-24,x*x+y*y);
  }

  const frequency = fraction => 20 * 1000 ** fraction;
  const position = hz => Math.log10(hz/20) / 3;

  function analyze(profile, rate = 48000) {
    check(Number.isFinite(rate) && rate > 40000, 'rate');
    const rows = profile.bands.filter(b=>b[1] !== 0).map(b=>coefficients(b,rate));
    const anchors = new Set(profile.bands.map(b=>b[0]));
    function at(hz) {
      check(hz >= 20 && hz <= 20000, 'frequency');
      return gainAt(hz);
    }
    function gainAt(hz) {
      const omega = 2 * Math.PI * hz / rate;
      const c = Math.cos(omega);
      const s = Math.sin(omega);
      let db = profile.gain;
      for (const row of rows) db += 10 * Math.log10(power(row,0,c,s) / power(row,3,c,s));
      return db;
    }
    function refine(a,b,max) {
      for (let n=0; n<16; n++) {
        const x=a+(b-a)/3, y=b-(b-a)/3;
        if ((gainAt(x)<gainAt(y))===max) a=x;
        else b=y;
      }
      return (a+b)/2;
    }
    // High-Q shelving can produce a resonance outside the plot. Include the
    // endpoints and search for peaks in both remaining frequency intervals,
    // in the same bilinear coordinate as the desktop response model.
    function outsidePeak(upper) {
      if (!rows.length) return profile.gain;
      const count=192;
      const span=upper ? rate/2-20000 : 20;
      const step=Math.tan(Math.PI*span/rate)/count;
      let nearHz=upper?rate/2:0, middleHz=nearHz;
      let near=gainAt(nearHz), middle=near, best=near;
      for (let i=1;i<=count;i++) {
        const offset=Math.atan(i*step)*rate/Math.PI;
        const hz=upper ? rate/2-offset : offset;
        const value=gainAt(hz);
        best=Math.max(best,value);
        if (i>1 && middle>=near && middle>=value && middle-Math.min(near,value)>1e-9) {
          const center=refine(Math.min(nearHz,hz),Math.max(nearHz,hz),true);
          best=Math.max(best,gainAt(center));
        }
        nearHz=middleHz;
        near=middle;
        middleHz=hz;
        middle=value;
      }
      return best;
    }
    // Include endpoints and center frequencies. Refine each local extremum
    // independently of the number of screen pixels available for the chart.
    const steps = 2048;
    const probes = Array.from({length:steps+1}, (_,i)=>at(frequency(i/steps)));
    for (let i=0; i<=steps; i++) {
      const lo = Math.max(0,i-1), hi = Math.min(steps,i+1);
      const left = probes[i] - probes[lo], right = probes[i] - probes[hi];
      if (Math.max(Math.abs(left),Math.abs(right)) < 1e-9 || left*right < 0) continue;
      anchors.add(refine(frequency(lo/steps),frequency(hi/steps),left+right>0));
    }
    const extrema = [...anchors].map(at);
    const peak = Math.max(...probes,...extrema);
    const trough = Math.min(...probes,...extrema);
    const fullPeak=Math.max(peak,outsidePeak(false),outsidePeak(true));
    const target = Math.floor((profile.gain - fullPeak - 1)*10 + 1e-6)/10;
    const suggested = Math.max(-30,Math.min(profile.gain,target));
    const canReserve=fullPeak-profile.gain-30<=-1+1e-6;
    // Web playback gets a separate attenuation if the imported file would
    // peak above -1 dB. Never boost or change the source TXT for the preview.
    const pad = Math.min(0,-1-fullPeak);
    function trace(count) {
      check(Number.isInteger(count) && count>=2 && count<=8192, 'count');
      const xs = new Set(anchors);
      for (let i=0; i<count; i++) xs.add(frequency(i/(count-1)));
      return [...xs].sort((a,b)=>a-b).map(hz=>[hz,at(hz)]);
    }
    return { rate, profile, rows, at, peak, trough, fullPeak, canReserve, suggested, pad, trace };
  }

  return { parse, toText, analyze, frequency, position };
})();
if (typeof module !== 'undefined') module.exports = TonePeq;
