'use strict';
// No hardware or Web Audio required. Supply Build/Tests for native comparisons.
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
const peq = require('../docs/peq.js');
const demo = require('../docs/tunings.js');
const ToneBlind = require('../docs/compare.js');
const src = path.resolve(__dirname, '../docs/examples');
let checks = 0;
function near(actual, expected, tolerance, label) {
  assert.ok(Number.isFinite(actual) && Math.abs(actual - expected) <= tolerance,
    label + ' (got ' + actual + ', expected ' + expected + ')');
  checks++;
}
const preset = 'Preamp: -4.25 dB\nFilter 3: ON PK Fc 1100 Hz Gain 6.75 dB Q 20';
const bell = peq.analyze(peq.parse(preset));
near(bell.at(1100), 2.5, 1e-7, 'bell center');
near(bell.peak, 2.5, .0001, 'peak between samples');
near(bell.pad, -3.5, .0001, 'preview headroom');
for (const kind of ['HSC', 'LSC']) {
  const filter = peq.analyze(peq.parse(preset.replace('PK',kind).replace('20','.707')));
  near(filter.at(1100), -.875, .00001, kind+' midpoint');
  near(filter.at(kind==='HSC'?20000:20), 2.5, .001, kind+' plateau');
  near(filter.at(kind==='HSC'?20:20000), -4.25, .001, kind+' far end');
  // At the displayed edge a +12 dB shelf adds 6 dB. At the end of the
  // sampled spectrum it adds 12 dB, and high Q can overshoot both.
  const hz=kind==='HSC'?20000:20;
  for (const rate of [44100,48000,88200,96000,192000]) {
    const model=q=>peq.analyze({gain:-6,bands:[[hz,12,q,kind]]},rate);
    const edge=model(.707);
    near(edge.peak,0,.0001,kind+' visible peak '+rate);
    near(edge.pad,-7,.0001,kind+' full-band preview trim '+rate);
    near(edge.fullPeak,6,.0001,kind+' full-band peak '+rate);
    near(edge.suggested,-13,.00001,kind+' full-band preamp '+rate);
    const resonant=model(20);
    near(resonant.peak,0,.0001,kind+' resonance outside the visible range '+rate);
    near(resonant.pad,-30.52047,.001,kind+' include off-screen resonance '+rate);
    assert.ok(!resonant.canReserve && edge.canReserve,'respect the file preamp range');
    checks++;
    near(resonant.suggested,-30,0,kind+' keep the file preamp in range '+rate);
    assert.ok(resonant.trace(32).every(([f])=>f>=20 && f<=20000),'no out-of-band plot coordinates');
    checks++;
  }
}
const split = peq.parse('\ufeff'+preset+'\r\nFilter 2: off hsc Fc 20 Hz Gain -12 dB Q 20');
near(split.bands.length, 1, 0, 'disabled band ignored');
near(split.bands[0][4], 3, 0, 'slot index retained');
for (const bad of [
  '', 'x'.repeat(32769), 'Preamp: -1 dB', preset.replace('PK','HP'),
  preset.replace('1100','NaN'),preset.replace('1100','1100.000000001'),preset.replace('1100','199999'),
  preset.replace('1100','19.9'), preset.replace('-4.25','-30.1'), preset.replace('ON','OFF'),
  preset.replace('6.75','+12.1'), preset.replace('Q 20','Q 0'), preset.replace('Q 20','Q 20.1'),
  preset.replace('3:','11:'), preset+'\nPreamp: 0 dB', preset+'\n'+preset.split('\n')[1],
  preset+'\nFilter 3: OFF PK Fc 20 Hz Gain 0 dB Q .7',
  preset+'\nFilter 1: OFF HSC Fc 20 Hz Gain -12 dB Q 21', preset.replace('ON','ONN')
]) {
  assert.throws(()=>peq.parse(bad), RangeError);
  checks++;
}
for (const sample of demo.slice(0,3)) {
  const data=peq.parse(fs.readFileSync(path.join(src,sample.name+'.txt'),'utf8'));
  assert.deepEqual(data.bands.map(b=>b.slice(0,4)),sample.bands.map(([hz,gain,q,kind='PK'])=>[hz,gain,q,kind]));
  near(data.gain,sample.gain,0,sample.name+' preamp');
  const model=peq.analyze(data);
  near(model.pad,0,0,'public example needs no additional attenuation');
  const curve=model.trace(240);
  assert.ok(curve.every(([x,y],i)=>x>=20&&x<=20000&&Number.isFinite(y)&&(!i||curve[i-1][0]<x)));
  for(const [hz] of sample.bands) assert.ok(curve.some(([x])=>x===hz),'true center belongs to graph');
  checks+=5;
}
near(peq.analyze(demo[3]).at(20),-6.6,0,'reference retains its level trim');
// Compare broad regions after preamp gain. The same musical accents should
// survive both a browser's sample rate and a change to a different DAC rate.
for (const rate of [44100,48000,88200,96000,192000]) {
  const [vocal,live,warm,flat]=demo.map(p=>peq.analyze(p,rate));
  function lead(model,others,frequencies,margin,area) {
    for (const hz of frequencies) {
      const difference=model.at(hz)-Math.max(...others.map(m=>m.at(hz)));
      assert.ok(difference>=margin,area+' at '+hz+' Hz, '+rate+' Hz sample rate: '+difference+' dB');
      checks++;
    }
  }
  lead(vocal,[live,warm,flat],[1400,1750,2200],2,'Vocal presence');
  lead(live,[vocal,warm,flat],[40,60,75],1,'Live low bass');
  lead(live,[vocal,warm,flat],[8000,10000,12000],1,'Live treble');
  lead(warm,[vocal,live,flat],[250,300,400],1.75,'Warm lower mids');
  for (const m of [vocal,live,warm]) {
    assert.ok(m.fullPeak<=-3 && m.pad===0,'public presets retain headroom at '+rate);
    checks++;
  }
}
const seeds=[.1,.99,.49,.8,.52];
const blind=new ToneBlind(2,1,()=>seeds.shift());
assert.equal(blind.answer('A'),false,'an unanswered trial stays active');
assert.equal(blind.active,2);
assert.equal(blind.choose('X'),2);
assert.equal(blind.choose('B'),1);
assert.equal(blind.choose('X'),2,'repeating X uses the same setting in the same trial');
for (const [i,expected] of [2,1,2,1,1].entries()) {
  assert.equal(blind.choose('X'),expected);
  blind.hear();
  assert.equal(blind.answer(i%2?'B':'A'),true);
  assert.equal(blind.answers.length,i+1);
}
assert.ok(blind.done);
assert.equal(blind.score,4);
assert.equal(blind.answer('B'),false);
assert.equal(seeds.length,0);
checks+=24;
const base=process.argv[2];
if (base) {
  const rows=fs.readFileSync(path.join(base,'response.csv'),'utf8').trim().split(/\r?\n/).slice(1);
  const profiles=new Map();
  for (const line of rows) {
    const [name,hz,db,max,min,preamp,fullPeak]=line.split(',');
    if (!profiles.has(name)) {
      const entry=peq.analyze(peq.parse(fs.readFileSync(path.join(base,name+'.txt'),'utf8')));
      profiles.set(name,entry);
      near(entry.peak,+max,.0001,name+' native peak');
      near(entry.trough,+min,.0001,name+' native trough');
      near(entry.suggested,+preamp,1e-7,name+' native suggestion');
      near(entry.fullPeak,+fullPeak,.0001,name+' native full-spectrum peak');
    }
    near(profiles.get(name).at(+hz),+db,1e-6,name+' at '+hz);
  }
  assert.equal(profiles.size,8);
  assert.equal(rows.length,2056);
  console.log('Compared with '+rows.length+' native frequency values.');
}
console.log('PASS '+checks+' PEQ checks');
