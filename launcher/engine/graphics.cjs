'use strict';

const fs = require('node:fs');
const path = require('node:path');

const PRESETS = Object.freeze({
  smooth: {
    label: 'Smooth Mac',
    description: 'A steady 60 FPS target with motion blur off and lighter shadows/effects.',
    settings: {
      bMotionBlur: 'False',
      bUseVSync: 'True',
      FrameRateLimit: '60.000000',
      bShowGrass: 'False',
    },
    scalability: {
      'sg.ViewDistanceQuality': '2',
      'sg.AntiAliasingQuality': '2',
      'sg.ShadowQuality': '1',
      'sg.PostProcessQuality': '1',
      'sg.TextureQuality': '2',
      'sg.EffectsQuality': '1',
      'sg.ResolutionQuality': '100.000000',
      'sg.FoliageQuality': '1',
    },
  },
  balanced: {
    label: 'Balanced',
    description: 'A steady 60 FPS target with medium-high detail and motion blur off.',
    settings: {
      bMotionBlur: 'False',
      bUseVSync: 'True',
      FrameRateLimit: '60.000000',
      bShowGrass: 'True',
    },
    scalability: {
      'sg.ViewDistanceQuality': '2',
      'sg.AntiAliasingQuality': '2',
      'sg.ShadowQuality': '2',
      'sg.PostProcessQuality': '2',
      'sg.TextureQuality': '2',
      'sg.EffectsQuality': '2',
      'sg.ResolutionQuality': '100.000000',
      'sg.FoliageQuality': '2',
    },
  },
  quality: {
    label: 'Quality',
    description: 'High detail, still capped at 60 FPS with motion blur off for comfort.',
    settings: {
      bMotionBlur: 'False',
      bUseVSync: 'True',
      FrameRateLimit: '60.000000',
      bShowGrass: 'True',
    },
    scalability: {
      'sg.ViewDistanceQuality': '3',
      'sg.AntiAliasingQuality': '3',
      'sg.ShadowQuality': '3',
      'sg.PostProcessQuality': '3',
      'sg.TextureQuality': '3',
      'sg.EffectsQuality': '3',
      'sg.ResolutionQuality': '100.000000',
      'sg.FoliageQuality': '3',
    },
  },
});

const CLIENT_SECTION = '[/Script/FortniteGame.FortGameUserSettings]';
const SCALABILITY_SECTION = '[ScalabilityGroups]';

function normalizePreset(value) {
  return Object.hasOwn(PRESETS, value) ? value : 'smooth';
}

function updateIniSection(lines, sectionName, values) {
  const wanted = new Map(Object.entries(values));
  let sectionStart = -1;
  let sectionEnd = lines.length;
  let inSection = false;

  for (let index = 0; index < lines.length; index += 1) {
    const line = lines[index];
    if (/^\s*\[.*\]\s*$/.test(line)) {
      if (inSection && sectionEnd === lines.length) sectionEnd = index;
      inSection = line.trim() === sectionName;
      if (inSection) sectionStart = index;
      continue;
    }
    if (!inSection) continue;
    const match = line.match(/^\s*([^=;]+?)\s*=/);
    if (!match) continue;
    const key = match[1].trim();
    if (wanted.has(key)) {
      lines[index] = `${key}=${wanted.get(key)}`;
      wanted.delete(key);
    }
  }

  if (sectionStart < 0) {
    if (lines.length && lines[lines.length - 1] !== '') lines.push('');
    lines.push(sectionName);
    sectionStart = lines.length - 1;
    sectionEnd = lines.length;
    inSection = true;
  }

  if (wanted.size) {
    const additions = [...wanted.entries()].map(([key, value]) => `${key}=${value}`);
    lines.splice(sectionEnd, 0, ...additions);
  }
  return lines;
}

function applyIniPreset(source, preset) {
  const lines = String(source || '').split(/\r?\n/);
  updateIniSection(lines, CLIENT_SECTION, preset.settings);
  updateIniSection(lines, SCALABILITY_SECTION, preset.scalability);
  return `${lines.join('\n').replace(/\n{3,}/g, '\n\n').replace(/\n*$/, '\n')}`;
}

function atomicWrite(filePath, content) {
  fs.mkdirSync(path.dirname(filePath), { recursive: true });
  const temporary = `${filePath}.${process.pid}.tmp`;
  fs.writeFileSync(temporary, content, 'utf8');
  fs.renameSync(temporary, filePath);
}

function engineConfigPaths(homeDir) {
  const local = path.join(
    homeDir,
    'Library',
    'Application Support',
    'Rewynd',
    'Engine',
    'prefix',
    'drive_c',
    'users',
    path.basename(homeDir),
    'AppData',
    'Local',
  );
  return {
    gameIni: path.join(local, 'FortniteGame', 'Saved', 'Config', 'WindowsClient', 'GameUserSettings.ini'),
    launcherSettings: path.join(local, 'RewyndHQ', 'Launcher', 'settings.json'),
  };
}

function applyGraphicsPreset({ homeDir, preset: requestedPreset }) {
  const name = normalizePreset(requestedPreset);
  const preset = PRESETS[name];
  const paths = engineConfigPaths(homeDir);
  let original = '';
  try { original = fs.readFileSync(paths.gameIni, 'utf8'); } catch { /* first launch */ }
  const next = applyIniPreset(original, preset);
  if (next !== original) atomicWrite(paths.gameIni, next);

  let launcherUpdated = false;
  try {
    const settings = JSON.parse(fs.readFileSync(paths.launcherSettings, 'utf8'));
    if (settings.Servers && typeof settings.Servers === 'object') {
      if (settings.Servers.BattleRoyaleInstances !== 1) {
        settings.Servers.BattleRoyaleInstances = 1;
        atomicWrite(paths.launcherSettings, `${JSON.stringify(settings, null, 2)}\n`);
      }
      launcherUpdated = true;
    }
  } catch {
    // Settings are created by the Engine on first run. One server is also the
    // Rewynd default, so a missing file does not block the graphics profile.
  }

  return { preset: name, ...paths, launcherUpdated };
}

module.exports = {
  PRESETS,
  normalizePreset,
  applyIniPreset,
  applyGraphicsPreset,
  engineConfigPaths,
};
