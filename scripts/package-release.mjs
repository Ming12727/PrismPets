import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const ROOT_DIR = path.dirname(path.dirname(__filename));
const DIST_DIR = path.join(ROOT_DIR, 'dist');

function parseArgs(argv) {
  let version = 'dev';
  let skipBuild = false;
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '--skip-build') {
      skipBuild = true;
    } else if (arg === '--version' && argv[i + 1]) {
      version = argv[++i].trim();
    } else if (arg.startsWith('--version=')) {
      version = arg.slice('--version='.length).trim();
    }
  }
  const safeVersion = version.replace(/[^0-9A-Za-z._-]/g, '-');
  if (!safeVersion) throw new Error(`Invalid version tag: ${version}`);
  return { version: safeVersion, skipBuild };
}

function psQuote(p) {
  return `'${p.replace(/'/g, "''")}'`;
}

function assertExists(relPath) {
  const full = path.join(ROOT_DIR, relPath);
  if (!fs.existsSync(full)) {
    throw new Error(`Required release file/directory missing: ${relPath}`);
  }
  return full;
}

function copyWebDir(srcDir, dstDir) {
  fs.mkdirSync(dstDir, { recursive: true });
  for (const entry of fs.readdirSync(srcDir, { withFileTypes: true })) {
    const src = path.join(srcDir, entry.name);
    const dst = path.join(dstDir, entry.name);
    if (entry.isDirectory()) {
      copyWebDir(src, dst);
    } else if (entry.isFile() && /\.(?:html|css|js|svg|png|ico)$/i.test(entry.name)) {
      fs.copyFileSync(src, dst);
    }
  }
}

const { version, skipBuild } = parseArgs(process.argv.slice(2));

if (!skipBuild) {
  console.log('[package] Building PrismPets.exe...');
  execFileSync(process.execPath, [path.join(ROOT_DIR, 'src', 'build.mjs')], { stdio: 'inherit' });
}

const requiredFiles = [
  'PrismPets.exe',
  'Microsoft.Web.WebView2.Core.dll',
  'WebView2Loader.dll',
  'assets/app.ico',
  'README.md',
  'README.en.md',
  'LICENSE',
  'NOTICE',
  'THIRD_PARTY_NOTICES.md',
  'CHANGELOG.md',
];
for (const rel of requiredFiles) assertExists(rel);
assertExists('web');

const stageRoot = path.join(DIST_DIR, 'stage');
const appStage = path.join(stageRoot, 'PrismPets');
const zipName = `PrismPets-${version}-win-x64.zip`;
const zipPath = path.join(DIST_DIR, zipName);
const sumsPath = path.join(DIST_DIR, 'SHA256SUMS.txt');

fs.rmSync(stageRoot, { recursive: true, force: true });
fs.mkdirSync(path.join(appStage, 'assets'), { recursive: true });
fs.mkdirSync(DIST_DIR, { recursive: true });

try {
  for (const rel of requiredFiles) {
    const src = path.join(ROOT_DIR, rel);
    const dst = path.join(appStage, rel);
    fs.mkdirSync(path.dirname(dst), { recursive: true });
    fs.copyFileSync(src, dst);
  }
  copyWebDir(path.join(ROOT_DIR, 'web'), path.join(appStage, 'web'));

  if (fs.existsSync(zipPath)) fs.unlinkSync(zipPath);

  console.log(`[package] Creating ${zipName}...`);
  const psScript = [
    '$ErrorActionPreference = "Stop"',
    `Compress-Archive -Path ${psQuote(appStage)} -DestinationPath ${psQuote(zipPath)} -CompressionLevel Optimal -Force`,
  ].join('; ');
  execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', psScript], { stdio: 'inherit' });

  const zipBuf = fs.readFileSync(zipPath);
  const sha256 = crypto.createHash('sha256').update(zipBuf).digest('hex');
  fs.writeFileSync(sumsPath, `${sha256}  ${zipName}\n`, 'utf8');

  console.log(`[package] Done: ${zipPath} (${zipBuf.length} bytes)`);
  console.log(`[package] SHA256: ${sha256}`);
} finally {
  fs.rmSync(stageRoot, { recursive: true, force: true });
}
