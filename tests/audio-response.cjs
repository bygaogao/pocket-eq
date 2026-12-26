'use strict';
// Render offline. These tests do not connect to the system audio output.
const fs=require('node:fs');
const path=require('node:path');
module.exports=async function measureResponse(page,check,out) {
  const measurements=await page.evaluate(async()=>{
    const fixtures=[...tunings,TonePeq.parse('Preamp: -1 dB\nFilter 1: ON LSC Fc 85 Hz Gain 4 dB Q .5\nFilter 2: ON HSC Fc 8700 Hz Gain 3 dB Q 1.25')];
    fixtures.push({gain:-7,bands:[
      [40,3.2,.75,'LSC'],[90,1.2,1.5],[200,-.8,4],[370,-2,.88],[710,-1,1.7],
      [1830,2,1.23],[4350,-3.5,.61],[7850,2.5,2.35],[13400,2,.5,'HSC'],[19800,-3.5,8]
    ]});
    // Four known edge cases. Probe the actual impulse at DC, Nyquist and
    // the two off-screen resonances independently of the plotted response.
    for (const q of [.707,20]) for (const [hz,kind] of [[20,'LSC'],[20000,'HSC']])
      fixtures.push({gain:-6,bands:[[hz,12,q,kind]]});
    const upper={44100:20594.98,48000:21138.67,96000:25244.53};
    const points=[20,48,110,320,850,1500,4200,8300,12900,20000];
    const report=[];
    for (const rate of [44100,48000,96000]) for (const [fixture,file] of fixtures.entries()) {
      // Let the low shelf's Q=20 tail decay before integrating the impulse.
      const length=fixture===8 ? rate*8 : rate;
      const ctx=new OfflineAudioContext(1,length,rate);
      const impulse=ctx.createBuffer(1,length,rate);
      impulse.getChannelData(0)[0]=1;
      const source=ctx.createBufferSource();
      source.buffer=impulse;
      const model=TonePeq.analyze(file,rate);
      const bank=new ToneBank(ctx,source,ctx.destination,[model],0,1);
      source.start();
      const output=await ctx.startRendering();
      const signal=output.getChannelData(0);
      const ends=[0,rate/2,14.1445,upper[rate]];
      for (const hz of fixture<6?points:[ends[fixture-6]]) {
        const omega=2*Math.PI*hz/ctx.sampleRate;
        let x=0,y=0;
        for (let i=0;i<signal.length;i++) {
          x+=signal[i]*Math.cos(omega*i);
          y-=signal[i]*Math.sin(omega*i);
        }
        const expected=fixture<6?model.at(hz)+model.pad:-1;
        const observed=20*Math.log10(Math.hypot(x,y));
        report.push({rate,fixture,hz,expected,observed,error:Math.abs(expected-observed)});
      }
      bank.dispose();
    }
    return report;
  });
  check(measurements.length===192,'measured six plotted profiles and four out-of-band fixtures at three rates');
  const worst=Math.max(...measurements.map(point=>point.error));
  for (const point of measurements) check(point.error<.01,'filter accuracy '+JSON.stringify(point));
  fs.writeFileSync(path.join(out,'web-audio.json'),JSON.stringify(measurements,null,2));
  console.log('Largest measured response deviation '+worst.toFixed(6)+' dB, '+measurements.length+' points');
};
