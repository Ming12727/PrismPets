import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import zlib from 'node:zlib';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const MACOS_DIR = path.dirname(__filename);
const ROOT_DIR = path.dirname(MACOS_DIR);
const RIG_PATH = path.join(ROOT_DIR, 'web', 'dual-mascot-rig.js');
const OUT_DIR = path.join(ROOT_DIR, '.tmp', 'macos-assets');
const ICONSET_DIR = path.join(OUT_DIR, 'AppIcon.iconset');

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
  return sandbox.module.exports;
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

function collectPixels(layers, palette, skipGrounded = true, tint = null) {
  const out = [];
  for (const layer of layers) {
    if (!layer || !Array.isArray(layer.rows) || !layer.rows.length) continue;
    if (skipGrounded && layer.grounded) continue;
    const ox = layer.ox || 0;
    const oy = layer.oy || 0;
    for (let ry = 0; ry < layer.rows.length; ry++) {
      const row = layer.rows[ry];
      for (let rx = 0; rx < row.length; rx++) {
        const ch = row[rx];
        if (ch === '.' || ch === ' ') continue;
        const css = tint || palette[ch];
        const rgba = parseColor(css);
        if (rgba && rgba[3] > 0) {
          out.push({ x: ox + rx, y: oy + ry, rgba });
        }
      }
    }
  }
  return out;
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
  ihdr[8] = 8;
  ihdr[9] = 6;
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const idat = zlib.deflateSync(raw, { level: 9 });
  return Buffer.concat([sig, pngChunk('IHDR', ihdr), pngChunk('IDAT', idat), pngChunk('IEND', Buffer.alloc(0))]);
}

function drawAppIcon(size, clawdPx, catPx) {
  const buf = Buffer.alloc(size * size * 4);
  const rect = (x, y, w, h, rgba) => {
    for (let dy = 0; dy < h; dy++) {
      const py = y + dy;
      if (py < 0 || py >= size) continue;
      for (let dx = 0; dx < w; dx++) {
        const px = x + dx;
        if (px < 0 || px >= size) continue;
        alphaBlendPixel(buf, (py * size + px) * 4, rgba);
      }
    }
  };
  if (size <= 16) {
    for (const p of clawdPx) rect(p.x, p.y + 3, 1, 1, p.rgba);
  } else {
    const grid = 24;
    const scale = Math.max(1, Math.floor(size / grid));
    const offX = Math.floor((size - grid * scale) / 2);
    const offY = Math.floor((size - grid * scale) / 2);
    for (const p of clawdPx) rect(offX + p.x * scale, offY + (p.y + 13) * scale, scale, scale, p.rgba);
    for (const p of catPx) rect(offX + (p.x + 8) * scale, offY + (p.y + 3) * scale, scale, scale, p.rgba);
  }
  return encodePng(size, buf);
}

function drawMenubarIcon(size, clawdLayers, palette) {
  const buf = Buffer.alloc(size * size * 4);
  const pixels = collectPixels(clawdLayers, palette, true);
  // Keep exact 1:1 silhouette with transparent eyes (template-friendly)
  const scale = Math.max(1, Math.floor(size / 16));
  const offX = Math.floor((size - 16 * scale) / 2);
  const offY = Math.floor((size - 10 * scale) / 2);
  for (const p of pixels) {
    // Render body in crisp black for macOS template icon (adapts automatically to light/dark menu bar)
    const isEye = p.rgba[0] < 40 && p.rgba[1] < 40 && p.rgba[2] < 40;
    if (isEye) continue;
    const color = [0, 0, 0, 255];
    for (let dy = 0; dy < scale; dy++) {
      for (let dx = 0; dx < scale; dx++) {
        const px = offX + p.x * scale + dx;
        const py = offY + p.y * scale + dy;
        if (px >= 0 && px < size && py >= 0 && py < size) {
          alphaBlendPixel(buf, (py * size + px) * 4, color);
        }
      }
    }
  }
  return encodePng(size, buf);
}

const rig = loadMascotRig();
const clawdLayers = rig.buildClipLayers('clawd', 'idle', 0);
const catLayers = rig.buildClipLayers('cat', 'idle', 0);
const clawdPx = collectPixels(clawdLayers, rig.PALETTES.clawd, true);
const catPx = collectPixels(catLayers, rig.PALETTES.cat, true);

fs.rmSync(OUT_DIR, { recursive: true, force: true });
fs.mkdirSync(ICONSET_DIR, { recursive: true });

const iconSpecs = [
  ['icon_16x16.png', 16],
  ['icon_16x16@2x.png', 32],
  ['icon_32x32.png', 32],
  ['icon_32x32@2x.png', 64],
  ['icon_128x128.png', 128],
  ['icon_128x128@2x.png', 256],
  ['icon_256x256.png', 256],
  ['icon_256x256@2x.png', 512],
  ['icon_512x512.png', 512],
  ['icon_512x512@2x.png', 1024],
];

for (const [name, size] of iconSpecs) {
  fs.writeFileSync(path.join(ICONSET_DIR, name), drawAppIcon(size, clawdPx, catPx));
}

fs.writeFileSync(path.join(OUT_DIR, 'menubar.png'), drawMenubarIcon(18, clawdLayers, rig.PALETTES.clawd));
fs.writeFileSync(path.join(OUT_DIR, 'menubar@2x.png'), drawMenubarIcon(36, clawdLayers, rig.PALETTES.clawd));

console.log('[macos-assets] Generated iconset and menubar template icons in', OUT_DIR);
