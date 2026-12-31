'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');

const ROOT = path.resolve(__dirname, '../..');
const SOURCE = path.join(ROOT, 'engine', 'source');
const sourceTest = {
  skip: fs.existsSync(SOURCE) ? false : 'Engine source is a local release-build input; source-only checks run when it is present',
};

function read(relative) {
  return fs.readFileSync(path.join(SOURCE, relative), 'utf8');
}

test('WPF UI keeps only Rewynd icon resources and explicit DPI awareness', sourceTest, () => {
  const project = read('ReTilted-Public.csproj');
  const window = read('ReTilted/Launcher/MainWindow.xaml');
  const splash = read('ReTilted/Launcher/Views/SplashWindow.cs');
  const manifest = read('app.manifest');
  const icon = fs.readFileSync(path.join(SOURCE, 'assets', 'rewynd.ico'));
  const mark = fs.readFileSync(path.join(SOURCE, 'assets', 'mark.png'));

  assert.match(project, /<ApplicationIcon>assets\/rewynd\.ico<\/ApplicationIcon>/);
  assert.match(project, /<ApplicationManifest>app\.manifest<\/ApplicationManifest>/);
  assert.match(project, /<Resource Include="assets\/rewynd\.ico"/);
  assert.doesNotMatch(project, /retilted\.ico|core_logo\.png|app\.ico/i);
  assert.doesNotMatch(`${window}\n${splash}`, /retilted\.ico|ReTiltedHQ/i);
  assert.match(window, /Icon="Assets\/rewynd\.ico"/);
  assert.match(window, /TextOptions\.TextRenderingMode="ClearType"/);
  assert.match(splash, /Assets\/rewynd\.ico/);
  assert.match(manifest, /<sm:dpiAware>true<\/sm:dpiAware>/);
  assert.match(manifest, /<sm2016:dpiAwareness>PerMonitorV2<\/sm2016:dpiAwareness>/);

  assert.equal(icon.readUInt16LE(0), 0);
  assert.equal(icon.readUInt16LE(2), 1);
  assert.equal(icon.readUInt16LE(4), 6);
  for (let index = 0; index < 6; index += 1) {
    const entry = 6 + index * 16;
    const size = icon.readUInt32LE(entry + 8);
    const offset = icon.readUInt32LE(entry + 12);
    assert.ok(size > 0 && offset + size <= icon.length);
    assert.equal(icon.subarray(offset, offset + 8).toString('hex'), '89504e470d0a1a0a');
  }
  assert.equal(mark.subarray(0, 8).toString('hex'), '89504e470d0a1a0a');
  assert.equal(mark.readUInt32BE(16), 512);
  assert.equal(mark.readUInt32BE(20), 512);
});

test('WPF startup fitting and Wine display repair remain connected', sourceTest, () => {
  const code = read('ReTilted/Launcher/MainWindow.xaml.cs');
  const installer = fs.readFileSync(path.join(ROOT, 'launcher', 'engine', 'install-mac.sh'), 'utf8');
  assert.match(code, /SourceInitialized[\s\S]*?FitStartupWindow\(\)/);
  assert.match(code, /Math\.Min\(Width, width\)/);
  assert.match(code, /Math\.Min\(Height, height\)/);
  assert.match(installer, /REWYND_RETINA:-auto/);
  assert.match(installer, /SCREEN_DPI=192/);
  assert.match(installer, /HKCU\\Software\\Wine\\Mac Driver' \/v RetinaMode/);
  assert.match(installer, /HKCU\\Control Panel\\Desktop' \/v LogPixels/);
  assert.match(installer, /HKCU\\Software\\Wine\\Fonts' \/v LogPixels/);
  assert.match(installer, /HKCU\\Control Panel\\Desktop' \/v FontSmoothingType/);
});
