const levels = [92, 75, 67, 62, 60, 53, 37, 42, 55, 63, 55, 62, 74, 64, 55, 31, 39, 51, 42, 90, 73, 65, 66, 57, 39, 30, 41, 51, 57, 56, 67, 67, 54, 53, 28, 44, 48, 54, 85, 69, 63, 56, 58, 35, 28, 55, 58, 57, 53, 71, 62, 52, 44, 32, 50, 36, 78, 85, 68, 63, 55, 53, 27, 40, 55, 58, 58, 54, 75, 58, 56, 38, 35, 54, 32, 100, 78, 63, 56, 57, 45, 24, 48, 52, 58, 56, 60, 71, 59, 51, 27, 39, 49, 40, 93, 70, 64, 56, 55, 45, 32, 45, 59, 69, 54, 66, 66, 53, 48, 23, 41, 48, 56, 88, 74, 63, 58, 51, 38, 27, 53, 60, 57, 52, 72, 67, 55, 42, 25, 50, 37, 75, 88, 70, 61, 55, 49, 25, 40, 53, 57, 57, 55, 77, 63, 59, 39, 27, 50, 33];

/* A small local file can have a real preview. Decoding is optional, never
 * blocks playback and never changes the source used by the media element. */
class LocalWave {
  constructor(update,decode=LocalWave.decode) {
    this.update=update;
    this.decode=decode;
    this.generation=0;
    this.running=false;
    this.ready=Promise.resolve();
    this.track(null);
  }

  track(file) {
    this.generation++;
    this.file=file;
    this.samples=this.pending=null;
    this.requested=false;
  }

  prepare(duration) {
    if (!this.file || this.requested || !Number.isFinite(duration) || duration<=0 ||
        duration>480 || this.file.size>32*1024*1024) return;
    this.requested=true;
    this.pending={file:this.file,id:this.generation};
    if (!this.running) this.ready=this.run();
  }

  async run() {
    this.running=true;
    try {
      while (this.pending) {
        const {file,id}=this.pending;
        this.pending=null;
        let data;
        try { data=await this.decode(file); }
        catch { continue; } // The standard progress bar is always available.
        if (id!==this.generation || !data.length || !data.numberOfChannels) continue;
        this.samples=LocalWave.summarize(data);
        this.update();
      }
    } finally { this.running=false; }
  }

  static async decode(file) {
    const Engine=window.OfflineAudioContext||window.webkitOfflineAudioContext;
    if (!Engine) throw Error('No offline decoder');
    const bytes=await file.arrayBuffer();
    const reader=new Engine(1,1,12000);
    return reader.decodeAudioData(bytes);
  }

  static summarize(data,bins=480) {
    const count=Math.min(data.length,bins);
    const channels=Array.from({length:Math.min(2,data.numberOfChannels)},(_,i)=>data.getChannelData(i));
    const span=data.length/count, stride=Math.max(1,Math.floor(span/384));
    const values=Array.from({length:count},(_,k)=>{
      const end=Math.floor((k+1)*span);
      let energy=0,n=0;
      for (let i=Math.floor(k*span);i<end;i+=stride) {
        for (const channel of channels) energy+=channel[i]*channel[i];
        n++;
      }
      return Math.sqrt(energy/Math.max(1,n*channels.length));
    });
    const max=Math.max(...values)||1;
    return values.map(level=>Math.round(100*level/max));
  }
}
if (typeof module!=='undefined') module.exports=LocalWave;
