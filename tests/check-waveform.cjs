'use strict';
// Plain arrays stand in for decoded channels. No files or sound devices.
const assert=require('node:assert/strict');
const LocalWave=require('../docs/waveform.js');
const pcm=(...channels)=>({
  length:channels[0].length,numberOfChannels:channels.length,
  getChannelData:index=>Float32Array.from(channels[index])
});
const first=pcm([0,0,1,-1,.2,.2,0,0],[0,0,-1,1,.2,.2,.5,-.5]);
const samples=LocalWave.summarize(first,4);
assert.equal(samples.length,4);
assert.equal(samples[0],0);
assert.equal(samples[1],100,'opposite channels are not cancelled');
assert.ok(samples[2]>0 && samples[2]<samples[3]);
assert.deepEqual(LocalWave.summarize(pcm([0,0,0,0]),2),[0,0]);
assert.equal(LocalWave.summarize(pcm([.5,.2])).length,2);

async function queue(){
  const small={name:'first',size:3200};
  const calls=[],painted=[];
  let finish;
  const view=new LocalWave(()=>painted.push(view.samples),input=>{
    calls.push(input.name);
    if(input.name==='first') return new Promise(resolve=>{finish=resolve;});
    if(input.name==='bad') return Promise.reject(new Error('unsupported waveform'));
    return Promise.resolve(pcm([.5,0,1]));
  });
  view.track(small);
  view.prepare(NaN);
  assert.equal(calls.length,0);
  view.prepare(24);
  view.prepare(24);
  assert.deepEqual(calls,['first'],'metadata event repetition is free');
  view.track({name:'second',size:300});
  view.prepare(20);
  view.track({name:'last',size:300});
  view.prepare(32);
  assert.equal(calls.length,1,'no concurrent whole-file decodes');
  finish(first);
  await view.ready;
  assert.deepEqual(calls,['first','last']);
  assert.deepEqual(painted,[view.samples]);
  assert.equal(view.samples.length,3);
  view.track(null);
  assert.equal(view.samples,null);
  view.track({name:'bad',size:120});
  view.prepare(19);
  await view.ready;
  assert.equal(view.samples,null);
  assert.equal(painted.length,1,'no stale waveform when decoding fails');
  view.track({name:'large',size:60*1024*1024});
  view.prepare(120);
  view.track({name:'long',size:8*1024*1024});
  view.prepare(600);
  assert.deepEqual(calls,['first','last','bad'],'skip the second decode for large or long tracks');
  console.log('PASS local waveform levels, stale reads, limits and recovery');
}
queue().catch(error=>{console.error(error);process.exitCode=1;});
