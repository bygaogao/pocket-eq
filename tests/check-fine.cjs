'use strict';
// Numeric round trips and editing gestures. Run with Node, no DOM required.
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
const peq = require('../docs/peq.js');
const examples = require('../docs/tunings.js');
const folder = path.resolve(__dirname, '../docs/examples');

const fixture = [
  'Preamp: -4.00000001 dB',
  'Filter 8: OFF HSC Fc 19421.12345678 Hz Gain 0.12345678 dB Q 19.00000001',
  'Filter 3: ON PK Fc 1100.12345678 Hz Gain -1.06666666 dB Q 2.125',
  'Filter 1: ON LSC Fc 52 Hz Gain 3.5 dB Q 0.74',
  'Filter 10: ON HSC Fc 9001 Hz Gain 0.00000001 dB Q 0.55555555'
].join('\r\n');
const original = peq.parse(fixture);
const text = peq.toText(original);
assert.equal(text.split('\r\n').length,12);
assert.ok(text.includes(fixture.split('\r\n')[1]));
assert.ok(text.includes('Filter 2: OFF PK Fc 632 Hz Gain 0.0 dB Q 0.707\r\n'));
assert.ok(text.includes('Gain 0.00000001 dB'));
assert.equal(peq.toText(peq.parse(text)),text);

for(const sample of examples.slice(0,3)) {
  const source=fs.readFileSync(path.join(folder,sample.name+'.txt'),'utf8');
  assert.equal(peq.toText(sample),source.replace(/\r?\n/g,'\r\n').trimEnd()+'\r\n');
}
assert.throws(()=>peq.toText(examples[3]),RangeError);
assert.throws(()=>peq.toText({...original,bands:[original.bands[0],original.bands[0]]}),RangeError);
assert.throws(()=>peq.toText({...original,bands:[[20,1,1,'bad']]}),RangeError);
assert.throws(()=>peq.toText({...original,gain:12.01}),RangeError);

const Fine = require('../docs/fine.js');
const doc = new Fine(original);
assert.equal(doc.modified,false);
assert.equal(doc.unexported,false);
assert.equal(doc.undoable,false);
assert.equal(doc.index,0);
assert.equal(doc.value,3.5);
doc.select(1);
assert.equal(doc.value,-1.06666666);
doc.step(.5);
assert.equal(doc.value,-.56666666);
assert.equal(original.bands[1][1],-1.06666666);
assert.equal(peq.toText(doc.current),text.replace('-1.06666666','-0.56666666'));
assert.equal(doc.modified,true);
assert.equal(doc.unexported,true);
doc.rememberExport();
assert.equal(doc.modified,true);
assert.equal(doc.unexported,false);
doc.begin();
for (let i=0;i<=50;i++) doc.set(i*.1);
doc.end();
assert.equal(doc.value,5);
assert.equal(doc.unexported,true);
doc.undo();
assert.equal(doc.value,-.56666666);
assert.equal(doc.unexported,false);
doc.undo();
assert.equal(doc.modified,false);
assert.equal(doc.unexported,false);
assert.equal(peq.toText(doc.current),text);
doc.redo();
assert.equal(doc.value,-.56666666);
assert.equal(doc.unexported,false);
doc.step(-.5);
assert.equal(doc.modified,false);
assert.equal(doc.redoable,false);
doc.select(-1);
assert.equal(doc.value,-4.00000001);
doc.step(-100);
assert.equal(doc.value,-30);
doc.select(2);
doc.step(100);
assert.equal(doc.value,12);
doc.undo();
assert.equal(doc.index,2);
assert.equal(doc.value,1e-8);
doc.undo();
assert.equal(doc.index,-1);
assert.equal(doc.value,-4.00000001);
assert.equal(doc.modified,false);
doc.redo();
doc.reset();
assert.equal(doc.modified,false);
doc.undo();
assert.equal(doc.current.gain,-30);
doc.redo();
assert.equal(doc.current.gain,original.gain);
assert.throws(()=>doc.select(-2),RangeError);
assert.throws(()=>doc.select(3),RangeError);
assert.throws(()=>doc.select(.5),RangeError);
assert.throws(()=>doc.set(Infinity),RangeError);
assert.throws(()=>doc.set(NaN),RangeError);
doc.select(0);
for (let i=0;i<100;i++) doc.set(i/10);
for (let i=0;i<64;i++) doc.undo();
assert.equal(doc.undoable,false);
assert.equal(doc.value,3.5);

const matrix = [20, 24.125, 2760.55757251, 19999.99999999, 20000];
let cases=0;
for(const hz of matrix) for(const q of [.1,.707,20]) for(const gain of [-12,-1e-8,0,1e-8,12]) {
  const model={gain:-6.5,bands:Array.from({length:10},(_,n)=>[hz,gain,q,['PK','LSC','HSC'][n%3],n+1])};
  const roundtrip=peq.parse(peq.toText(model));
  assert.deepEqual(roundtrip.bands,model.bands);
  cases++;
}
console.log('PASS fine adjustment history, enabled & disabled filters, all public TXT files, '+cases+' ten-band round trips');
