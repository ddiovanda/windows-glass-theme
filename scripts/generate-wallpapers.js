// Pure Node.js 1920x1080 Clean Glassmorphism Wallpaper Generator (zero external deps)
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const OUT_DIR = path.join(__dirname, '..', 'wallpapers');
if (!fs.existsSync(OUT_DIR)) fs.mkdirSync(OUT_DIR, { recursive: true });

const W = 1920;
const H = 1080;

const WALLPAPERS = [
  {
    id: 'midnight-silk',
    base: [[6, 11, 22], [14, 29, 58], [9, 18, 36]],
    orbs: [
      { x: 0.22, y: 0.28, r: 0.56, c: [56, 130, 246], a: 0.44 },
      { x: 0.78, y: 0.22, r: 0.50, c: [99, 102, 241], a: 0.34 },
      { x: 0.62, y: 0.78, r: 0.58, c: [14, 165, 233], a: 0.28 },
      { x: 0.14, y: 0.86, r: 0.40, c: [148, 163, 184], a: 0.14 }
    ],
    waveColor: [186, 218, 255],
    waveAlpha: 0.065
  },
  {
    id: 'nordic-aurora',
    base: [[4, 17, 24], [9, 36, 49], [7, 21, 36]],
    orbs: [
      { x: 0.30, y: 0.20, r: 0.58, c: [45, 212, 191], a: 0.38 },
      { x: 0.74, y: 0.34, r: 0.52, c: [56, 189, 248], a: 0.32 },
      { x: 0.52, y: 0.80, r: 0.54, c: [99, 102, 241], a: 0.26 }
    ],
    waveColor: [167, 243, 208],
    waveAlpha: 0.07
  },
  {
    id: 'alabaster-pearl',
    base: [[221, 231, 245], [238, 242, 251], [230, 235, 245]],
    orbs: [
      { x: 0.22, y: 0.24, r: 0.58, c: [147, 197, 253], a: 0.50 },
      { x: 0.80, y: 0.26, r: 0.54, c: [216, 180, 254], a: 0.42 },
      { x: 0.52, y: 0.82, r: 0.58, c: [165, 243, 252], a: 0.44 },
      { x: 0.14, y: 0.78, r: 0.42, c: [253, 230, 138], a: 0.24 }
    ],
    waveColor: [255, 255, 255],
    waveAlpha: 0.28
  },
  {
    id: 'velvet-dusk',
    base: [[16, 11, 25], [30, 19, 51], [11, 14, 28]],
    orbs: [
      { x: 0.24, y: 0.30, r: 0.55, c: [168, 85, 247], a: 0.40 },
      { x: 0.76, y: 0.25, r: 0.50, c: [236, 72, 153], a: 0.30 },
      { x: 0.58, y: 0.78, r: 0.56, c: [59, 130, 246], a: 0.30 }
    ],
    waveColor: [244, 180, 255],
    waveAlpha: 0.065
  },
  {
    id: 'graphite-minimal',
    base: [[10, 13, 18], [23, 29, 39], [12, 16, 24]],
    orbs: [
      { x: 0.32, y: 0.26, r: 0.58, c: [148, 163, 184], a: 0.20 },
      { x: 0.76, y: 0.68, r: 0.54, c: [71, 85, 105], a: 0.32 },
      { x: 0.18, y: 0.80, r: 0.44, c: [100, 116, 139], a: 0.18 }
    ],
    waveColor: [255, 255, 255],
    waveAlpha: 0.04
  }
];

// CRC32 table for PNG chunks
const crcTable = new Uint32Array(256);
for (let n = 0; n < 256; n++) {
  let c = n;
  for (let k = 0; k < 8; k++) c = (c & 1) ? (0xedb88320 ^ (c >>> 1)) : (c >>> 1);
  crcTable[n] = c >>> 0;
}

function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = crcTable[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function pngChunk(type, data) {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length, 0);
  const t = Buffer.from(type, 'ascii');
  const crcBuf = Buffer.alloc(4);
  crcBuf.writeUInt32BE(crc32(Buffer.concat([t, data])), 0);
  return Buffer.concat([len, t, data, crcBuf]);
}

function encodePNG(width, height, rawScanlines) {
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 2; // RGB
  ihdr[10] = 0;
  ihdr[11] = 0;
  ihdr[12] = 0;

  const idat = zlib.deflateSync(rawScanlines, { level: 3 });
  return Buffer.concat([
    sig,
    pngChunk('IHDR', ihdr),
    pngChunk('IDAT', idat),
    pngChunk('IEND', Buffer.alloc(0))
  ]);
}

function generateOne(wp) {
  const stride = W * 3 + 1;
  const raw = Buffer.alloc(stride * H);
  const [c0, c1, c2] = wp.base;
  const maxDim = Math.max(W, H);

  // Precompute orb params in pixel space
  const orbs = wp.orbs.map(o => ({
    cx: o.x * W,
    cy: o.y * H,
    invR: 1 / (o.r * maxDim),
    r: o.c[0], g: o.c[1], b: o.c[2],
    a: o.a
  }));

  // Precompute 3 smooth silk wave curves across X
  const waveY = [new Float32Array(W), new Float32Array(W), new Float32Array(W)];
  for (let x = 0; x < W; x++) {
    const nx = x / W;
    waveY[0][x] = H * (0.30 + 0.08 * Math.sin(nx * Math.PI * 1.6 + 0.4));
    waveY[1][x] = H * (0.52 + 0.09 * Math.sin(nx * Math.PI * 1.8 - 0.8));
    waveY[2][x] = H * (0.74 + 0.07 * Math.sin(nx * Math.PI * 1.5 + 1.5));
  }

  for (let y = 0; y < H; y++) {
    const rowStart = y * stride;
    raw[rowStart] = 0; // Filter type 0 (None)
    const ny = y / H;

    for (let x = 0; x < W; x++) {
      const nx = x / W;
      // Diagonal 3-stop base gradient
      const t = (nx + ny) * 0.5;
      let r, g, b;
      if (t < 0.5) {
        const k = t * 2;
        r = c0[0] + (c1[0] - c0[0]) * k;
        g = c0[1] + (c1[1] - c0[1]) * k;
        b = c0[2] + (c1[2] - c0[2]) * k;
      } else {
        const k = (t - 0.5) * 2;
        r = c1[0] + (c2[0] - c1[0]) * k;
        g = c1[1] + (c2[1] - c1[1]) * k;
        b = c1[2] + (c2[2] - c1[2]) * k;
      }

      // Blend ambient mesh orbs
      for (let i = 0; i < orbs.length; i++) {
        const o = orbs[i];
        const dx = x - o.cx;
        const dy = y - o.cy;
        const d = Math.sqrt(dx * dx + dy * dy) * o.invR;
        if (d < 1) {
          const falloff = (1 - d) * (1 - d) * o.a;
          r = r * (1 - falloff) + o.r * falloff;
          g = g * (1 - falloff) + o.g * falloff;
          b = b * (1 - falloff) + o.b * falloff;
        }
      }

      // Soft silk ribbons for glass refraction depth
      let waveHit = 0;
      if (y > waveY[0][x]) waveHit += 1;
      if (y > waveY[1][x]) waveHit += 1;
      if (y > waveY[2][x]) waveHit += 1;
      if (waveHit > 0) {
        const wa = wp.waveAlpha * waveHit * 0.55;
        r = r * (1 - wa) + wp.waveColor[0] * wa;
        g = g * (1 - wa) + wp.waveColor[1] * wa;
        b = b * (1 - wa) + wp.waveColor[2] * wa;
      }

      // Subtle dithering to prevent gradient banding on 8-bit displays
      const dither = ((x * 37 + y * 17) & 3) * 0.25 - 0.375;
      const idx = rowStart + 1 + x * 3;
      raw[idx] = Math.max(0, Math.min(255, (r + dither) | 0));
      raw[idx + 1] = Math.max(0, Math.min(255, (g + dither) | 0));
      raw[idx + 2] = Math.max(0, Math.min(255, (b + dither) | 0));
    }
  }

  const outPath = path.join(OUT_DIR, `${wp.id}.png`);
  fs.writeFileSync(outPath, encodePNG(W, H, raw));
  return outPath;
}

if (require.main === module) {
  for (const wp of WALLPAPERS) {
    const p = generateOne(wp);
    console.log('Generated:', p);
  }
}

module.exports = { WALLPAPERS, generateOne, OUT_DIR };
