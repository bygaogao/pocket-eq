// Optional artwork source. Install @resvg/resvg-js 2.6.2 to regenerate.
// No Node dependency at build time. All pixels go into the checked-in ICOs.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const { Resvg } = require('@resvg/resvg-js');

const source = path.resolve(__dirname, '../src');
const mark = fs.readFileSync(path.join(source, 'ToneDeckLogo.svg'), 'utf8')
  .replace(/<svg[^>]*>|<\/svg>/g, '');
const symbols = {
  eq1: 'M9 8L12 6H14V14H16V16H9V14H12V8.4L9 10.4Z',
  eq2: 'M8 9.5C8 7.35 9.6 6 12 6C14.4 6 16 7.16 16 9.1C16 10.6 15 11.7 13.35 12.73L11.55 14H16V16H8V14.12L11.9 11.24C13.25 10.3 13.66 9.83 13.66 9.17C13.66 8.42 13 7.94 12 7.94C10.95 7.94 10.35 8.55 10.35 9.5Z',
  eq3: 'M8 8.95C8.12 7.12 9.65 6 12 6C14.29 6 15.78 7.11 15.78 8.77C15.78 9.8 15.12 10.52 14.06 10.85C15.3 11.15 16 11.93 16 13.12C16 14.92 14.34 16 11.93 16C9.44 16 8 14.93 8 13H10.27C10.38 13.8 10.97 14.16 12 14.16C12.99 14.16 13.62 13.7 13.62 13C13.62 12.31 12.92 11.93 11.73 11.93H10.75V10.08H11.73C12.85 10.08 13.41 9.65 13.41 8.99C13.41 8.27 12.88 7.87 11.92 7.87C11.03 7.87 10.48 8.29 10.3 8.95Z',
  bypass: 'M7 11H16V13.5H7Z'
};
const sizes = [16, 20, 24, 28, 32, 36, 40, 48, 64];

function art(state, dark) {
  const ink = dark ? '#FAF8F4' : '#191714';
  const logo = mark.replace('#171411', ink).replace('#FF5A36', dark ? '#FF7654' : '#DC3815');
  const knockout = '<defs><mask id="gap" maskUnits="userSpaceOnUse" x="0" y="0" width="16" height="16">' +
    '<rect width="16" height="16" fill="white"/><path d="' + symbols[state] +
    '" stroke="black" stroke-width="1.6" stroke-linejoin="round"/></mask></defs>';
  return knockout + '<g mask="url(#gap)"><g transform="translate(-.35,-.45) scale(.18)">' + logo + '</g></g>' +
    '<path fill="' + ink + '" d="' + symbols[state] + '"/>';
}
function render(size, body) {
  return new Resvg('<svg xmlns="http://www.w3.org/2000/svg" width="' + size +
    '" height="' + size + '" viewBox="0 0 16 16">' + body + '</svg>',
    {font: {loadSystemFonts: false}}).render();
}

function dib(size, rgba) {
  // Positive-height 32-bit icon bitmap, bottom-up BGRA and an aligned AND mask.
  const stride = Math.ceil(size / 32) * 4;
  const bytes = Buffer.alloc(40 + size * (size * 4 + stride));
  bytes.writeUInt32LE(40);
  bytes.writeUInt32LE(size, 4);
  bytes.writeUInt32LE(size * 2, 8);
  bytes.writeUInt16LE(1, 12);
  bytes.writeUInt16LE(32, 14);
  bytes.writeUInt32LE(size * size * 4, 20);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const src = ((size - y - 1) * size + x) * 4;
      const dest = 40 + (y * size + x) * 4;
      const alpha = rgba[src + 3];
      if (!alpha) {
        bytes[40 + size * size * 4 + y * stride + (x >> 3)] |= 128 >> (x & 7);
        continue;
      }
      // resvg returns premultiplied RGBA. Windows ICOs use straight alpha.
      for (let ch = 0; ch < 3; ch++) {
        bytes[dest + ch] = Math.min(255, Math.round(rgba[src + 2 - ch] * 255 / alpha));
      }
      bytes[dest + 3] = alpha;
    }
  }
  return bytes;
}
function encode(body) {
  const directory = Buffer.alloc(6 + sizes.length * 16);
  directory.writeUInt16LE(1, 2);
  directory.writeUInt16LE(sizes.length, 4);
  let offset = directory.length;
  const frames = sizes.map((n, i) => {
    const frame = dib(n, render(n, body).pixels);
    const entry = 6 + 16 * i;
    directory[entry] = directory[entry + 1] = n;
    directory.writeUInt16LE(1, entry + 4);
    directory.writeUInt16LE(32, entry + 6);
    directory.writeUInt32LE(frame.length, entry + 8);
    directory.writeUInt32LE(offset, entry + 12);
    offset += frame.length;
    return frame;
  });
  return Buffer.concat([directory, ...frames]);
}

for (const scheme of ['light', 'dark']) {
  for (const state of Object.keys(symbols)) {
    const file = path.join(source, 'Icons', scheme + '-' + state + '.ico');
    const data = encode(art(state, scheme === 'dark'));
    if (process.argv.includes('--check')) {
      if (!data.equals(fs.readFileSync(file))) throw Error('Stale icon ' + file);
    } else {
      fs.writeFileSync(file, data);
    }
  }
}
console.log('Verified ' + (2 * Object.keys(symbols).length * sizes.length) + ' native tray frames.');
