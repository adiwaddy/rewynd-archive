/* Copies the mirrored Rewynd outfit catalog and sprite sheets into the
   renderer so the desktop locker stays fully offline and private. */
const fs = require('node:fs');
const path = require('node:path');

const launcherRoot = path.resolve(__dirname, '..');
const projectRoot = path.resolve(launcherRoot, '..');
const catalogSource = path.join(projectRoot, 'public', 'cosmetics', 'outfits.json');
const atlasSource = path.join(projectRoot, 'public', 'cosmetics', 'atlas');
const catalogTarget = path.join(launcherRoot, 'renderer', 'cosmetics.json');
const atlasTarget = path.join(launcherRoot, 'renderer', 'cosmetics', 'atlas');

if (!fs.existsSync(catalogSource) || !fs.existsSync(atlasSource)) {
  console.error('[rewynd] Missing public/cosmetics catalog or atlas. Run "npm run sync:cosmetics" in the project root first.');
  process.exit(1);
}

fs.mkdirSync(path.dirname(catalogTarget), { recursive: true });
fs.copyFileSync(catalogSource, catalogTarget);
fs.rmSync(atlasTarget, { recursive: true, force: true });
fs.mkdirSync(path.dirname(atlasTarget), { recursive: true });
fs.cpSync(atlasSource, atlasTarget, { recursive: true });

let files = 0;
let bytes = 0;
for (const entry of fs.readdirSync(atlasTarget, { withFileTypes: true })) {
  if (!entry.isFile()) continue;
  files += 1;
  bytes += fs.statSync(path.join(atlasTarget, entry.name)).size;
}
console.log(`[rewynd] Synced mirrored cosmetics → launcher/renderer (${files} sprite sheets, ${(bytes / 1024 / 1024).toFixed(1)} MB)`);
