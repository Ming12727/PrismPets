import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const ROOT_DIR = path.dirname(path.dirname(__filename));
const DEFAULT_VERSION = '1.0.2903.40';

function parseArgs(argv) {
  let version = DEFAULT_VERSION;
  let force = false;
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '--force') {
      force = true;
    } else if (arg === '--version' && argv[i + 1]) {
      version = argv[++i].trim();
    } else if (arg.startsWith('--version=')) {
      version = arg.slice('--version='.length).trim();
    }
  }
  if (!/^[0-9A-Za-z._-]+$/.test(version)) {
    throw new Error(`Invalid WebView2 SDK version: ${version}`);
  }
  return { version, force };
}

function psQuote(p) {
  return `'${p.replace(/'/g, "''")}'`;
}

const { version, force } = parseArgs(process.argv.slice(2));
const coreDll = path.join(ROOT_DIR, 'Microsoft.Web.WebView2.Core.dll');
const loaderDll = path.join(ROOT_DIR, 'WebView2Loader.dll');

if (!force && fs.existsSync(coreDll) && fs.existsSync(loaderDll)) {
  console.log('[fetch-webview2] WebView2 DLLs already exist in project root (use --force to re-download).');
  process.exit(0);
}

const tmpDir = path.join(ROOT_DIR, '.tmp', `webview2-${version}`);
const nupkgPath = path.join(tmpDir, `microsoft.web.webview2.${version}.nupkg`);
const url = `https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/${version}/microsoft.web.webview2.${version}.nupkg`;

fs.rmSync(tmpDir, { recursive: true, force: true });
fs.mkdirSync(tmpDir, { recursive: true });

try {
  console.log(`[fetch-webview2] Downloading Microsoft.Web.WebView2 ${version} from NuGet...`);
  execFileSync('curl.exe', ['-fsSL', '--retry', '3', '-o', nupkgPath, url], { stdio: 'inherit' });

  console.log('[fetch-webview2] Extracting x64 runtime DLLs...');
  const psScript = [
    '$ErrorActionPreference = "Stop"',
    'Add-Type -AssemblyName System.IO.Compression.FileSystem',
    `$zip = [System.IO.Compression.ZipFile]::OpenRead(${psQuote(nupkgPath)})`,
    'try {',
    '  $targets = @{',
    `    'lib/net462/Microsoft.Web.WebView2.Core.dll' = ${psQuote(coreDll)}`,
    `    'runtimes/win-x64/native/WebView2Loader.dll' = ${psQuote(loaderDll)}`,
    '  }',
    '  foreach ($key in $targets.Keys) {',
    '    $entry = $zip.GetEntry($key)',
    '    if ($null -eq $entry) { throw "Missing entry in nupkg: $key" }',
    '    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $targets[$key], $true)',
    '  }',
    '} finally {',
    '  $zip.Dispose()',
    '}',
  ].join('\n');

  execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', psScript], { stdio: 'inherit' });

  const coreSize = fs.statSync(coreDll).size;
  const loaderSize = fs.statSync(loaderDll).size;
  console.log(`[fetch-webview2] Ready: Microsoft.Web.WebView2.Core.dll (${coreSize} bytes), WebView2Loader.dll (${loaderSize} bytes)`);
} finally {
  fs.rmSync(tmpDir, { recursive: true, force: true });
  const tmpRoot = path.join(ROOT_DIR, '.tmp');
  try {
    if (fs.existsSync(tmpRoot) && fs.readdirSync(tmpRoot).length === 0) {
      fs.rmdirSync(tmpRoot);
    }
  } catch {}
}
