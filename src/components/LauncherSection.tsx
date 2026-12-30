import {
  Apple, Check, Download, HardDrive, Laptop, Monitor, ShieldCheck, Sparkles, WifiOff, Zap,
} from 'lucide-react';

const RELEASE = 'https://github.com/adiwaddy/rewynd-archive/releases/download/v1.0.0';

const DOWNLOADS = {
  macArm: `${RELEASE}/Rewynd-1.0.0-arm64.dmg`,
  macIntel: `${RELEASE}/Rewynd-1.0.0-x64.dmg`,
  win: `${RELEASE}/Rewynd-Setup-1.0.0.exe`,
  winZip: `${RELEASE}/Rewynd-Windows-1.0.0.zip`,
  sums: `${RELEASE}/SHA256SUMS.txt`,
};

const FEATURES = [
  'Native Apple silicon & Intel builds, plus Windows 10/11',
  'The whole browser arena bundled for offline play',
  'A tidy library for all fifteen eras with one-click drops',
  'A local locker, career card and Focus Mode — zero logins',
];

export default function LauncherSection() {
  return (
    <section id="launcher" className="section launcher-section">
      <div className="launcher-copy">
        <span className="kicker lime">03 / The launcher</span>
        <h2>Your desktop<br /><em>drop zone.</em></h2>
        <p className="launcher-lead">
          A small, fast companion app for macOS and Windows. It keeps every era in one library, launches the full arena
          offline in a click and never asks you to sign in.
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
              <em>Apple silicon · .dmg</em>
            </span>
            <span className="dl-arrow"><Download size={18} /></span>
          </a>
          <a className="download-card" href={DOWNLOADS.macIntel} download>
            <span className="dl-icon"><Laptop size={21} /></span>
            <span className="dl-copy">
              <strong>Intel Mac</strong>
              <em>x64 · .dmg</em>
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
          <span><Sparkles size={13} /> Version 1.0.0 · all 15 eras</span>
          <a href={DOWNLOADS.sums} target="_blank" rel="noreferrer"><ShieldCheck size={13} /> SHA-256 checksums</a>
          <span><Zap size={13} /> ~115 MB download</span>
        </div>
      </div>

      <div className="launcher-visual">
        <div className="launcher-glow" aria-hidden="true" />
        <div className="launcher-window">
          <div className="launcher-window-bar">
            <span className="win-dots"><i /><i /><i /></span>
            <span>REWYND LAUNCHER</span>
            <span className="win-version">v1.0.0</span>
          </div>
          <img src="./launcher-preview.png" alt="Rewynd Launcher home screen with the era library and one-click drop button" loading="lazy" />
        </div>
        <div className="launcher-tag tag-offline"><WifiOff size={14} /><span><strong>Plays offline</strong><em>zero connection needed</em></span></div>
        <div className="launcher-tag tag-native"><Zap size={14} /><span><strong>Instant launch</strong><em>bundled local arena</em></span></div>
      </div>
    </section>
  );
}
