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
  'Home: one coherent season library',
  'Season: download one complete build at a time',
  'Play: open the installed real Engine locally',
  'Locker: keep outfit choices on your device',
];

export default function LauncherSection() {
  return (
    <section id="launcher" className="section launcher-section">
      <div className="launcher-copy">
        <span className="kicker lime">03 / Download + Play</span>
        <h2>One season.<br /><em>One real Engine.</em></h2>
        <p className="launcher-lead">
          From Home, choose Season, download one full build, then Play or open Locker. Rewynd Launcher uses a token-protected
          Chrome bridge for local status and Play; GPU streaming is a separate fallback only when a real runner is available.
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
          <span><Sparkles size={13} /> Version 1.1.0 · one full season per install</span>
          <a href={DOWNLOADS.sums} target="_blank" rel="noreferrer"><ShieldCheck size={13} /> SHA-256 checksums</a>
          <a href="./downloads/install-mac.sh" download><Terminal size={13} /> Mac engine script</a>
        </div>

        <div className="launcher-setup" aria-label="Launcher setup instructions">
          <details>
            <summary>Mac setup</summary>
            <p>
              Choose Apple silicon or Intel, open the downloaded DMG, and move Rewynd to Applications. Apple silicon
              needs macOS 14.6+ and Rosetta when prompted. These builds are unsigned, so macOS may ask you to confirm
              <strong> Open</strong> from Finder. The Apple silicon Engine path is the verified Mac path; Intel Engine support is not claimed as verified.
            </p>
          </details>
          <details>
            <summary>Windows setup</summary>
            <p>
              Download the Windows installer, or unzip the portable package and open Rewynd. The installer and portable
              build are unsigned, so SmartScreen may ask for confirmation. The Launcher then guides the real Engine setup on Windows 10/11 x64.
            </p>
          </details>
          <details>
            <summary>Connect from desktop Chrome</summary>
            <p>
              Install and open Rewynd Launcher, return to this tab, and choose <strong>Connect local Engine</strong>.
              Approve this exact website origin in the native Launcher dialog. Chrome receives session credentials only
              after that approval; it cannot silently install or launch the Engine.
            </p>
          </details>
        </div>

        <div id="locker" className="locker-local-note">
          <strong>Locker · local by design</strong>
          <span>Open Locker in the Launcher to keep outfit choices and career files on your device. No website sign-in is needed.</span>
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
          <img src="./launcher-preview.png" alt="Rewynd Launcher Home with the real season library and Play action" loading="lazy" />
        </div>
        <div className="launcher-window secondary engine">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>REWYND ENGINE</span>
            <span className="win-version">macOS</span>
          </div>
          <img src="./launcher-engine.png" alt="Rewynd Launcher downloading one complete season package for the real Engine" loading="lazy" />
        </div>
        <div className="launcher-window secondary locker">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>LOCKER</span>
            <span className="win-version">LOCAL</span>
          </div>
          <img src="./launcher-locker.png" alt="Rewynd Launcher Locker with locally stored outfit choices" loading="lazy" />
        </div>
        <div className="launcher-tag tag-offline"><Zap size={14} /><span><strong>Real Engine</strong><em>desktop Play</em></span></div>
        <div className="launcher-tag tag-native"><Zap size={14} /><span><strong>One-click engine</strong><em>Rewynd Engine for Mac</em></span></div>
      </div>
    </section>
  );
}
