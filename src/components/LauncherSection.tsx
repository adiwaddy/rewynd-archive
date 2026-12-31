import {
  Apple, Check, Download, HardDrive, Laptop, Monitor, ShieldCheck, Sparkles, Terminal, Zap,
} from 'lucide-react';

const RELEASE = 'https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0';

const DOWNLOADS = {
  macArm: `${RELEASE}/Rewynd-1.1.0-arm64.dmg`,
  macIntel: `${RELEASE}/Rewynd-1.1.0-x64.dmg`,
  win: `${RELEASE}/Rewynd-Setup-1.1.0.exe`,
  winZip: `${RELEASE}/Rewynd-Windows-1.1.0.zip`,
  engine: `${RELEASE}/Rewynd-Engine-1.1.0.zip`,
  sums: `${RELEASE}/SHA256SUMS.txt`,
};

const FEATURES = [
  'Native Apple silicon & Intel builds, plus Windows 10/11',
  'Secure Chrome pairing for local Engine status and Play',
  'One-click Rewynd Engine install for macOS — no terminal or admin password',
  'Local career/locker data and shared season chunk downloads',
];

export default function LauncherSection() {
  return (
    <section id="launcher" className="section launcher-section">
      <div className="launcher-copy">
        <span className="kicker lime">04 / The launcher</span>
        <h2>The full game.<br /><em>On your desktop.</em></h2>
        <p className="launcher-lead">
          Rewynd Launcher pairs with Chrome through rewynd://play and a token-protected loopback bridge. It reports local
          Engine and season status, opens the real client, and installs it on macOS from the Engine tab—no web-game substitute.
        </p>
        <ul className="launcher-features">
          {FEATURES.map((feature) => (
            <li key={feature}><span><Check size={13} /></span>{feature}</li>
          ))}
        </ul>

        <div className="download-grid">
          <a className="download-card primary" href={DOWNLOADS.macArm} download>
            <span className="dl-icon"><Apple size={22} /></span>
            <span className="dl-copy">
              <strong>Download for macOS</strong>
              <em>Apple silicon · .dmg · v1.1.0</em>
            </span>
            <span className="dl-arrow"><Download size={18} /></span>
          </a>
          <a className="download-card" href={DOWNLOADS.macIntel} download>
            <span className="dl-icon"><Laptop size={21} /></span>
            <span className="dl-copy">
              <strong>Intel Mac</strong>
              <em>x64 · .dmg · v1.1.0</em>
            </span>
            <span className="dl-arrow"><Download size={17} /></span>
          </a>
          <a className="download-card primary" href={DOWNLOADS.win} download>
            <span className="dl-icon"><Monitor size={22} /></span>
            <span className="dl-copy">
              <strong>Download for Windows</strong>
              <em>Windows 10 / 11 · installer</em>
            </span>
            <span className="dl-arrow"><Download size={18} /></span>
          </a>
          <a className="download-card" href={DOWNLOADS.winZip} download>
            <span className="dl-icon"><HardDrive size={21} /></span>
            <span className="dl-copy">
              <strong>Windows portable</strong>
              <em>No install · .zip</em>
            </span>
            <span className="dl-arrow"><Download size={17} /></span>
          </a>
        </div>

        <div className="launcher-meta">
          <span><Sparkles size={13} /> Version 1.1.0 · all 15 eras</span>
          <a href={DOWNLOADS.sums} target="_blank" rel="noreferrer"><ShieldCheck size={13} /> SHA-256 checksums</a>
          <a href="./downloads/install-mac.sh" download><Terminal size={13} /> Mac engine script</a>
        </div>
      </div>

      <div className="launcher-visual launcher-showcase">
        <div className="launcher-glow" aria-hidden="true" />
        <div className="launcher-window main">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>REWYND LAUNCHER</span>
            <span className="win-version">v1.1.0</span>
          </div>
          <img src="./launcher-preview.png" alt="Rewynd Launcher home screen with official key art, featured modes and one-click play" loading="lazy" />
        </div>
        <div className="launcher-window secondary engine">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>REWYND ENGINE</span>
            <span className="win-version">macOS</span>
          </div>
          <img src="./launcher-engine.png" alt="Rewynd Launcher Engine tab installing the full local engine on macOS" loading="lazy" />
        </div>
        <div className="launcher-window secondary locker">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>LOCKER</span>
            <span className="win-version">15 / 15</span>
          </div>
          <img src="./launcher-locker.png" alt="Rewynd Launcher locker with all fifteen era outfits unlocked" loading="lazy" />
        </div>
        <div className="launcher-tag tag-offline"><Zap size={14} /><span><strong>Real Engine</strong><em>desktop Play</em></span></div>
        <div className="launcher-tag tag-native"><Zap size={14} /><span><strong>One-click engine</strong><em>Rewynd Engine for Mac</em></span></div>
      </div>
    </section>
  );
}
