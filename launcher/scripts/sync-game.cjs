/* Copies the production website build into launcher/game so the launcher can
   bundle the whole arena and serve it offline from 127.0.0.1. */
const fs = require('node:fs');
const path = require('node:path');

const launcherRoot = path.resolve(__dirname, '..');
const source = path.resolve(launcherRoot, '..', 'dist');
const target = path.join(launcherRoot, 'game');

if (!fs.existsSync(path.join(source, 'index.html'))) {
  console.error('[rewynd] Missing ../dist/index.html. Run "npm run build" in the project root first.');
  process.exit(1);
}

fs.rmSync(target, { recursive: true, force: true });
fs.cpSync(source, target, { recursive: true });

let files = 0;
let bytes = 0;
function walk(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) walk(full);
    else {
      files += 1;
      bytes += fs.statSync(full).size;
    }
  }
}
walk(target);
console.log(`[rewynd] Synced arena build → launcher/game (${files} files, ${(bytes / 1024 / 1024).toFixed(2)} MB)`);
