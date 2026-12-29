import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import zlib from 'node:zlib';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const SRC_DIR = path.dirname(__filename);
const ROOT_DIR = path.dirname(SRC_DIR);
const ASSETS_DIR = path.join(ROOT_DIR, 'assets');
const WEB_DIR = path.join(ROOT_DIR, 'web');
const ICO_PATH = path.join(ASSETS_DIR, 'app.ico');
const BANNER_PATH = path.join(ASSETS_DIR, 'hero-banner.svg');
const EXE_PATH = path.join(ROOT_DIR, 'PrismPets.exe');
const RIG_PATH = path.join(WEB_DIR, 'dual-mascot-rig.js');

const GENERATE_BANNER = process.argv.includes('--banner');
const SELFTEST_BUILD = process.argv.includes('--selftest');
const OUT_EXE_PATH = SELFTEST_BUILD ? path.join(ROOT_DIR, 'PrismPets.SelfTest.exe') : EXE_PATH;

// Load dual-mascot-rig.js in a clean VM sandbox (works cleanly even under "type": "module")
function loadMascotRig() {
  const code = fs.readFileSync(RIG_PATH, 'utf8');
  const sandbox = {
    module: { exports: {} },
    exports: {},
    performance,
    console,
    Math,
    Set,
    Map,
    WeakMap,
    Object,
    Array,
    Number,
    String,
    Boolean,
    RegExp,
    Date,
    JSON,
    Error,
    isFinite,
    parseFloat,
    parseInt,
    setTimeout,
    clearTimeout,
    setInterval,
    clearInterval,
  };
  sandbox.globalThis = sandbox;
  sandbox.window = sandbox;
  vm.runInNewContext(code, sandbox, { filename: RIG_PATH });
  const rig = sandbox.module.exports;
  if (!rig || typeof rig.buildClipLayers !== 'function' || !rig.PALETTES) {
    throw new Error('Failed to load mascot rig exports from ' + RIG_PATH);
  }
  return rig;
}

function parseColor(raw) {
  if (!raw || typeof raw !== 'string') return null;
  const s = raw.trim();
  if (s[0] === '#') {
    const hex = s.slice(1);
    if (hex.length === 6) {
      return [
        parseInt(hex.slice(0, 2), 16),
        parseInt(hex.slice(2, 4), 16),
        parseInt(hex.slice(4, 6), 16),
        255,
      ];
    }
    if (hex.length === 3) {
      return [
        parseInt(hex[0] + hex[0], 16),
        parseInt(hex[1] + hex[1], 16),
        parseInt(hex[2] + hex[2], 16),
        255,
      ];
    }
  }
  const m = s.match(/^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*,\s*([\d.]+))?\s*\)$/i);
  if (m) {
    return [
      Math.round(Number(m[1])),
      Math.round(Number(m[2])),
      Math.round(Number(m[3])),
      m[4] !== undefined ? Math.round(Math.max(0, Math.min(1, Number(m[4]))) * 255) : 255,
    ];
  }
  return null;
}

function collectPixels(layers, palette, baseX, baseY, opts = {}) {
  const skipGrounded = !!opts.skipGrounded;
  const tintOverride = opts.tintOverride || null;
  const pixels = [];
  for (const layer of layers) {
    if (!layer || !Array.isArray(layer.rows) || !layer.rows.length) continue;
    if (skipGrounded && layer.grounded) continue;
    const ox = baseX + (layer.ox || 0);
    const oy = baseY + (layer.oy || 0);
    for (let ry = 0; ry < layer.rows.length; ry++) {
      const row = layer.rows[ry];
      for (let rx = 0; rx < row.length; rx++) {
        const ch = row[rx];
        if (ch === '.' || ch === ' ') continue;
        const resolved = ch === '#' ? palette['#'] : palette[ch];
        const cssColor = tintOverride || resolved;
        if (!cssColor) continue;
        const rgba = parseColor(cssColor);
        if (!rgba || rgba[3] <= 0) continue;
        pixels.push({ x: ox + rx, y: oy + ry, css: cssColor, rgba });
      }
    }
  }
  return pixels;
}

function alphaBlendPixel(buf, idx, rgba) {
  const sa = rgba[3] / 255;
  const da = buf[idx + 3] / 255;
  const outA = sa + da * (1 - sa);
  if (outA <= 0) return;
  buf[idx] = Math.round((rgba[0] * sa + buf[idx] * da * (1 - sa)) / outA);
  buf[idx + 1] = Math.round((rgba[1] * sa + buf[idx + 1] * da * (1 - sa)) / outA);
  buf[idx + 2] = Math.round((rgba[2] * sa + buf[idx + 2] * da * (1 - sa)) / outA);
  buf[idx + 3] = Math.round(outA * 255);
}

// Simple CRC32 for PNG chunks
const CRC_TABLE = new Uint32Array(256);
for (let i = 0; i < 256; i++) {
  let c = i;
  for (let k = 0; k < 8; k++) c = (c & 1) ? (0xedb88320 ^ (c >>> 1)) : (c >>> 1);
  CRC_TABLE[i] = c >>> 0;
}
function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}
function pngChunk(type, data) {
  const t = Buffer.from(type, 'ascii');
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length, 0);
  const crcBuf = Buffer.alloc(4);
  crcBuf.writeUInt32BE(crc32(Buffer.concat([t, data])), 0);
  return Buffer.concat([len, t, data, crcBuf]);
}

function encodePng(size, rgbaBuf) {
  const raw = Buffer.alloc((size * 4 + 1) * size);
  const rowBytes = size * 4;
  for (let y = 0; y < size; y++) {
    const outOff = y * (rowBytes + 1);
    raw[outOff] = 0;
    rgbaBuf.copy(raw, outOff + 1, y * rowBytes, (y + 1) * rowBytes);
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(size, 0);
  ihdr.writeUInt32BE(size, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const idat = zlib.deflateSync(raw, { level: 9 });
  return Buffer.concat([sig, pngChunk('IHDR', ihdr), pngChunk('IDAT', idat), pngChunk('IEND', Buffer.alloc(0))]);
}

function renderExactIconPng(size, clawdNoShadow, catNoShadow) {
  const rgbaBuf = Buffer.alloc(size * size * 4);
  const drawRect = (x, y, w, h, rgba) => {
    for (let dy = 0; dy < h; dy++) {
      const py = y + dy;
      if (py < 0 || py >= size) continue;
      for (let dx = 0; dx < w; dx++) {
        const px = x + dx;
        if (px < 0 || px >= size) continue;
        alphaBlendPixel(rgbaBuf, (py * size + px) * 4, rgba);
      }
    }
  };

  if (size <= 16) {
    // 1:1 pixel-exact Clawd (16x10) centered cleanly on 16x16
    const scale = 1;
    const offX = 0;
    const offY = 3;
    for (const p of clawdNoShadow) {
      drawRect(offX + p.x * scale, offY + p.y * scale, scale, scale, p.rgba);
    }
  } else {
    // Integer-scaled 24x24 pixel grid: exact Gemini Cat stacked atop exact Clawd (zero overlap, zero blur)
    const grid = 24;
    const scale = Math.max(1, Math.floor(size / grid));
    const offX = Math.floor((size - grid * scale) / 2);
    const offY = Math.floor((size - grid * scale) / 2);
    // Cat occupies x=10..23, y=2..12; Clawd occupies x=0..15, y=13..22
    for (const p of clawdNoShadow) {
      drawRect(offX + p.x * scale, offY + (p.y + 13) * scale, scale, scale, p.rgba);
    }
    for (const p of catNoShadow) {
      drawRect(offX + (p.x + 8) * scale, offY + (p.y + 3) * scale, scale, scale, p.rgba);
    }
  }
  return encodePng(size, rgbaBuf);
}

function buildIco(sizes, clawdNoShadow, catNoShadow) {
  const pngs = sizes.map((s) => ({ size: s, data: renderExactIconPng(s, clawdNoShadow, catNoShadow) }));
  const header = Buffer.alloc(6);
  header.writeUInt16LE(0, 0);
  header.writeUInt16LE(1, 2); // icon
  header.writeUInt16LE(pngs.length, 4);
  let offset = 6 + pngs.length * 16;
  const entries = pngs.map((p) => {
    const e = Buffer.alloc(16);
    e[0] = p.size >= 256 ? 0 : p.size;
    e[1] = p.size >= 256 ? 0 : p.size;
    e[2] = 0;
    e[3] = 0;
    e.writeUInt16LE(1, 4);
    e.writeUInt16LE(32, 6);
    e.writeUInt32LE(p.data.length, 8);
    e.writeUInt32LE(offset, 12);
    offset += p.data.length;
    return e;
  });
  return Buffer.concat([header, ...entries, ...pngs.map((p) => p.data)]);
}

function pixelsToSvgRects(pixels, scale) {
  return pixels
    .map((p) => {
      const m = p.css.match(/^rgba\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*([\d.]+)\s*\)$/i);
      if (m) {
        const fill = `rgb(${p.rgba[0]},${p.rgba[1]},${p.rgba[2]})`;
        const op = Number(m[1]).toFixed(2);
        return `    <rect x="${p.x * scale}" y="${p.y * scale}" width="${scale}" height="${scale}" fill="${fill}" fill-opacity="${op}"/>`;
      }
      return `    <rect x="${p.x * scale}" y="${p.y * scale}" width="${scale}" height="${scale}" fill="${p.css}"/>`;
    })
    .join('\n');
}

function generateHeroBanner(rig) {
  const clawdPx = collectPixels(rig.buildClipLayers('clawd', 'idle', 0), rig.PALETTES.clawd, 0, 0);
  const catPx = collectPixels(rig.buildClipLayers('cat', 'idle', 0), rig.PALETTES.cat, 0, 0);
  const coffeePx = collectPixels([rig.PROPS.habCoffee], rig.PALETTES.clawd, 0, 0);
  const noteRaw = rig.SYMS.note;
  const sparkRaw = rig.SYMS.spark;
  const notePx = collectPixels([{ ox: 0, oy: 0, rows: noteRaw.rows }], rig.PALETTES.clawd, 0, 0, { tintOverride: '#f3c6b5' });
  const sparkPx = collectPixels([{ ox: 0, oy: 0, rows: sparkRaw.rows }], rig.PALETTES.clawd, 0, 0, { tintOverride: '#c9bbf5' });

  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="920" height="240" viewBox="0 0 920 240" role="img" aria-label="Prism Pets — Zero-Injection Windows Desktop Pets">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%" stop-color="#141519"/>
      <stop offset="55%" stop-color="#191b22"/>
      <stop offset="100%" stop-color="#211d24"/>
    </linearGradient>
    <radialGradient id="glowWarm" cx="72%" cy="74%" r="36%">
      <stop offset="0%" stop-color="#d97757" stop-opacity="0.22"/>
      <stop offset="100%" stop-color="#d97757" stop-opacity="0"/>
    </radialGradient>
    <radialGradient id="glowViolet" cx="84%" cy="56%" r="30%">
      <stop offset="0%" stop-color="#947fd6" stop-opacity="0.24"/>
      <stop offset="100%" stop-color="#947fd6" stop-opacity="0"/>
    </radialGradient>
    <pattern id="grid" width="24" height="24" patternUnits="userSpaceOnUse">
      <path d="M 24 0 L 0 0 0 24" fill="none" stroke="rgba(255,255,255,0.035)" stroke-width="1"/>
    </pattern>
  </defs>

  <!-- Card frame -->
  <rect x="0.5" y="0.5" width="919" height="239" rx="18" fill="url(#bg)" stroke="rgba(255,255,255,0.10)"/>
  <rect x="1" y="1" width="918" height="238" rx="17" fill="url(#grid)"/>
  <rect x="1" y="1" width="918" height="238" rx="17" fill="url(#glowWarm)"/>
  <rect x="1" y="1" width="918" height="238" rx="17" fill="url(#glowViolet)"/>

  <!-- Subtle desktop baseline -->
  <line x1="56" y1="196" x2="864" y2="196" stroke="rgba(255,255,255,0.08)" stroke-width="1"/>

  <!-- Left typography -->
  <g font-family="'Segoe UI', 'Microsoft YaHei UI', system-ui, sans-serif">
    <rect x="56" y="48" width="136" height="24" rx="12" fill="rgba(217,119,87,0.16)" stroke="rgba(217,119,87,0.42)"/>
    <circle cx="71" cy="60" r="3.5" fill="#d97757"/>
    <text x="82" y="64" font-size="11.5" font-weight="600" fill="#f3c6b5" letter-spacing="0.4">ZERO INJECTION</text>

    <text x="56" y="122" font-size="48" font-weight="700" fill="#f4f6fa" letter-spacing="-0.8">Prism Pets</text>
    <text x="56" y="156" font-size="15.5" fill="#aeb6c7">Windows 11 DirectComposition 逐像素透明桌宠 · 零注入 · 隐私安全</text>

    <!-- Feature pills -->
    <g font-size="11.5" fill="#d0d6e2">
      <rect x="56" y="170" width="96" height="20" rx="6" fill="rgba(255,255,255,0.06)"/>
      <text x="104" y="184" text-anchor="middle">8-bit Alpha</text>
      <rect x="160" y="170" width="94" height="20" rx="6" fill="rgba(255,255,255,0.06)"/>
      <text x="207" y="184" text-anchor="middle">Raw Input</text>
      <rect x="262" y="170" width="104" height="20" rx="6" fill="rgba(255,255,255,0.06)"/>
      <text x="314" y="184" text-anchor="middle">Window Perch</text>
      <rect x="374" y="170" width="84" height="20" rx="6" fill="rgba(255,255,255,0.06)"/>
      <text x="416" y="184" text-anchor="middle">GPL-3.0</text>
    </g>
  </g>

  <!-- Right scene: pixel-exact sprites generated from web/dual-mascot-rig.js -->
  <g shape-rendering="crispEdges">
    <!-- Floating note (SYMS.note, scale 4) -->
    <g transform="translate(658,92)">
${pixelsToSvgRects(notePx, 4)}
    </g>

    <!-- Floating spark (SYMS.spark, scale 4) -->
    <g transform="translate(762,84)">
${pixelsToSvgRects(sparkPx, 4)}
    </g>

    <!-- Clawd (idle tick 0, scale 6) -->
    <g transform="translate(570,130)">
${pixelsToSvgRects(clawdPx, 6)}
    </g>

    <!-- Gemini Cat (idle tick 0, scale 6) -->
    <g transform="translate(690,130)">
${pixelsToSvgRects(catPx, 6)}
    </g>

    <!-- Habitat Coffee (PROPS.habCoffee, scale 5) -->
    <g transform="translate(814,156)">
${pixelsToSvgRects(coffeePx, 5)}
    </g>
  </g>
</svg>
`;
  fs.writeFileSync(BANNER_PATH, svg, 'utf8');
  console.log('[build] Generated', BANNER_PATH);
}

function findCsc() {
  const winDir = process.env.WINDIR || 'C:\\Windows';
  const candidates = [
    path.join(winDir, 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe'),
    path.join(winDir, 'Microsoft.NET', 'Framework', 'v4.0.30319', 'csc.exe'),
  ];
  for (const p of candidates) {
    if (fs.existsSync(p)) return p;
  }
  throw new Error('csc.exe (.NET Framework 4.x) not found');
}

const rig = loadMascotRig();
const clawdNoShadow = collectPixels(rig.buildClipLayers('clawd', 'idle', 0), rig.PALETTES.clawd, 0, 0, { skipGrounded: true });
const catNoShadow = collectPixels(rig.buildClipLayers('cat', 'idle', 0), rig.PALETTES.cat, 0, 0, { skipGrounded: true });

fs.mkdirSync(ASSETS_DIR, { recursive: true });
fs.writeFileSync(ICO_PATH, buildIco([16, 24, 32, 48, 64, 256], clawdNoShadow, catNoShadow));
console.log('[build] Generated', ICO_PATH, '(' + fs.statSync(ICO_PATH).size + ' bytes)');

if (GENERATE_BANNER) {
  generateHeroBanner(rig);
}

const csc = findCsc();
const args = [
  '/nologo',
  '/utf8output',
  '/codepage:65001',
  '/target:winexe',
  '/platform:x64',
  '/optimize+',
  ...(SELFTEST_BUILD ? ['/define:SELFTEST'] : []),
  `/win32icon:${ICO_PATH}`,
  `/win32manifest:${path.join(SRC_DIR, 'app.manifest')}`,
  `/out:${OUT_EXE_PATH}`,
  '/r:System.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Web.Extensions.dll',
  `/r:${path.join(ROOT_DIR, 'Microsoft.Web.WebView2.Core.dll')}`,
  path.join(SRC_DIR, 'Program.cs'),
];

console.log('[build] Compiling with', csc, SELFTEST_BUILD ? '(SELFTEST)' : '(RELEASE)');
execFileSync(csc, args, { stdio: 'inherit' });
console.log('[build] Built', OUT_EXE_PATH, '(' + fs.statSync(OUT_EXE_PATH).size + ' bytes)');
