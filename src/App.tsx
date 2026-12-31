import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ArrowRight, ChevronLeft, ChevronRight, Download, Focus, Menu, Play, RotateCcw, ShieldCheck, Sparkles, X, Zap,
} from 'lucide-react';
import { Brand, BrandMark } from './components/Brand';
import CloudPlay, { CloudBadge } from './components/CloudPlay';
import EraStage from './components/EraStage';
import FaqSection from './components/FaqSection';
import FocusDoc from './components/FocusDoc';
import LauncherSection from './components/LauncherSection';
import { DEFAULT_ERA_ID, ERAS, getEra } from './data/eras';
import { loadProfile, saveProfile, type Profile } from './lib/profile';

function initialEraFromUrl(): number {
  try {
    const params = new URLSearchParams(window.location.search);
    const raw = params.get('era');
    if (raw !== null) {
      const id = Number(raw);
      if (Number.isInteger(id) && id >= 0 && id < ERAS.length) return id;
    }
  } catch {
    /* ignore */
  }
  return DEFAULT_ERA_ID;
}

function shouldAutoplay(): boolean {
  try {
    const params = new URLSearchParams(window.location.search);
    return params.get('play') === '1' || params.get('autoplay') === '1';
  } catch {
    return false;
  }
}

/* Preserve callsign and other local preferences supplied by direct links. */
function loadInitialProfile(): Profile {
  const profile = loadProfile();
  let changed = false;
  try {
    const params = new URLSearchParams(window.location.search);
    const callsign = params.get('callsign');
    if (callsign) {
      const clean = callsign.trim().slice(0, 18);
      if (clean && clean !== profile.callsign) {
        profile.callsign = clean;
        changed = true;
      }
    }
    const sound = params.get('sound');
    if (sound === '0' || sound === '1') {
      const next = sound === '1';
      if (profile.sound !== next) {
        profile.sound = next;
        changed = true;
      }
    }
    const camo = params.get('camo');
    if (camo === '0' || camo === '1') {
      const next = camo === '1';
      if (profile.camoOnBlur !== next) {
        profile.camoOnBlur = next;
        changed = true;
      }
    }
    const outfit = Number(params.get('outfit'));
    if (Number.isInteger(outfit) && outfit >= 0 && outfit < ERAS.length && profile.outfit !== outfit) {
      profile.outfit = outfit;
      changed = true;
    }
  } catch {
    /* ignore */
  }
  if (changed) saveProfile(profile);
  return profile;
}

const MARQUEE_ITEMS = [
  'Local first', '15 eras', 'Focus Mode', 'Mac + Windows', 'Real local Engine', 'GPU fallback', 'One more drop', 'Chrome control',
];

const MODES = [
  { name: 'Battle Royale', tag: 'Solo · 24 players', art: 'solo', era: 14 },
  { name: 'Siphon', tag: 'Fast fights · full heals', art: 'siphon', era: 9 },
  { name: '50 v 50', tag: 'Two teams · one island', art: 'fifty', era: 11 },
  { name: 'Galactus', tag: 'Season finale event', art: 'galactus', era: 13 },
  { name: 'Classic', tag: 'The original drop', art: 'classic', era: 0 },
  { name: 'Cyclone', tag: 'High-mobility mode', art: 'cyclone', era: 6 },
  { name: 'Disco Domination', tag: 'Capture the dance floors', art: 'disco', era: 12 },
  { name: 'The Combine', tag: 'Warm up · hit the range', art: 'combine', era: 3 },
];

const HERO_MODES = ['solo', 'siphon', 'fifty', 'galactus'];

export default function App({ onShowIndex, startCloudOnOpen = false }: { onShowIndex: () => void; startCloudOnOpen?: boolean }) {
  const initialEra = useMemo(() => initialEraFromUrl(), []);
  const [eraId, setEraId] = useState(initialEra);
  const [playRequest, setPlayRequest] = useState(() => (shouldAutoplay() || startCloudOnOpen ? 1 : 0));
  const [focusOpen, setFocusOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const [profile, setProfile] = useState<Profile>(() => loadInitialProfile());
  const railRef = useRef<HTMLDivElement>(null);

  const era = getEra(eraId);

  /* Keep the local callsign and preferences in sync when profile settings change. */
  useEffect(() => {
    const onProfile = (event: Event) => {
      const detail = (event as CustomEvent<Profile>).detail;
      setProfile(detail ?? loadProfile());
    };
    window.addEventListener('rewynd:profile', onProfile);
    return () => window.removeEventListener('rewynd:profile', onProfile);
  }, []);

  /* Lock page scroll behind Focus Mode. */
  useEffect(() => {
    document.body.classList.toggle('no-scroll', focusOpen);
    return () => document.body.classList.remove('no-scroll');
  }, [focusOpen]);

  /* Global Focus Mode hotkey. */
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.code === 'Backquote') {
        e.preventDefault();
        setFocusOpen((open) => !open);
      } else if (e.code === 'Escape' && focusOpen) {
        setFocusOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [focusOpen]);

  useEffect(() => {
    if (!focusOpen) return;
    setMenuOpen(false);
  }, [focusOpen]);

  const startPlay = useCallback((id: number) => {
    setEraId(id);
    setPlayRequest((request) => request + 1);
    setFocusOpen(false);
    setMenuOpen(false);
    try {
      const url = new URL(window.location.href);
      url.searchParams.set('era', String(id));
      url.searchParams.delete('play');
      url.searchParams.delete('autoplay');
      window.history.replaceState(null, '', url);
    } catch {
      /* ignore */
    }
  }, []);

  const scrollRail = (dir: number) => {
    railRef.current?.scrollBy({ left: dir * 460, behavior: 'smooth' });
  };

  const selectEra = (id: number) => {
    setEraId(id);
  };

  return (
    <>
      <a className="skip-link" href="#top">Skip to content</a>

      <header className="site-header">
        <div className="header-inner">
          <Brand />
          <nav className={`site-nav ${menuOpen ? 'open' : ''}`} aria-label="Primary">
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); startPlay(eraId); }}>Play</button>
            <a href="#eras" onClick={() => setMenuOpen(false)}>Eras</a>
            <a href="#launcher" onClick={() => setMenuOpen(false)}>Launcher</a>
            <a href="#modes" onClick={() => setMenuOpen(false)}>Modes</a>
            <a href="#faq" onClick={() => setMenuOpen(false)}>FAQ</a>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); onShowIndex(); }}>Index</button>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); setFocusOpen(true); }}>
              <Focus size={14} /> Focus <kbd>~</kbd>
            </button>
          </nav>
          <div className="header-actions">
            <button type="button" className="btn btn-lime btn-small header-play" onClick={() => startPlay(eraId)}>
              <Play size={14} fill="currentColor" /> Play free
            </button>
            <button
              type="button"
              className="menu-toggle"
              aria-label={menuOpen ? 'Close menu' : 'Open menu'}
              aria-expanded={menuOpen}
              onClick={() => setMenuOpen((open) => !open)}
            >
              {menuOpen ? <X size={21} /> : <Menu size={21} />}
            </button>
          </div>
        </div>
      </header>

      <main>
        {/* ------------------------------------------------------------ HERO */}
        <section
          id="top"
          className="hero hero-console"
          style={{
            ['--accent' as string]: era.accent,
            ['--accent2' as string]: era.accent2,
            ['--era-bg' as string]: era.bg,
          }}
        >
          <div className="hero-keyart" aria-hidden="true" style={{ backgroundImage: "url('./hero-keyart.jpg')" }} />
          <div className="hero-shade" aria-hidden="true" />
          <div className="hero-inner">
            <div className="hero-copy">
              <div className="hero-kicker">
                <span className="pulse-dot" /> Live now · 15 eras · one island
              </div>
              <h1>{era.name}</h1>
              <p className="hero-tagline">{era.subtitle}</p>
              <p className="hero-sub">
                Chrome connects to Rewynd Launcher and opens the full Rewynd Engine on this Mac or PC. No remote video is needed for local play.
                If this device cannot run the real client, choose the explicit GPU-stream fallback. There is no browser arena or silent substitute.
              </p>
              <CloudPlay
                eraId={eraId}
                eraName={era.name}
                playerName={profile.callsign}
                launchRequest={playRequest}
              />
              <div className="hero-actions hero-secondary-actions">
                <a className="btn btn-ghost-dark btn-lg" href="#launcher">
                  <Download size={17} /> Get the launcher
                </a>
              </div>
              <div className="hero-proof">
                <div><strong>LOCAL</strong><span>full Engine on device</span></div>
                <div><strong>15</strong><span>era choices</span></div>
                <div><strong>1</strong><span>real client, no substitutes</span></div>
                <div><strong>100%</strong><span>local career data</span></div>
              </div>
            </div>

            <div className="hero-visual-console">
              <div className="hero-season-badge">
                <span>ERA {String(era.id + 1).padStart(2, '0')} / {ERAS.length}</span>
                <strong>{era.build}</strong>
              </div>
              <button type="button" className="hero-feature-tile" onClick={() => startPlay(eraId)}>
                <img src="./art/modes/solo.jpg" alt="" />
                <span className="hero-feature-shade" aria-hidden="true" />
                <span className="hero-feature-copy">
                  <em>Featured drop</em>
                  <strong>{era.name}</strong>
                  <span>{era.subtitle} · {era.bots} player lobby</span>
                </span>
                <span className="hero-feature-play" aria-hidden="true"><Play size={20} fill="currentColor" /></span>
              </button>
              <div className="hero-mode-strip" aria-label="Featured modes">
                {HERO_MODES.map((art) => (
                  <button key={art} type="button" onClick={() => startPlay(eraId)} aria-label={`Play ${era.name}`}>
                    <img src={`./art/modes/${art}.jpg`} alt="" />
                  </button>
                ))}
              </div>
            </div>
          </div>
          <div className="hero-live-strip">
            <button type="button" onClick={() => startPlay(eraId)}><strong className="good">PLAY</strong><span>drop into {era.name}</span></button>
            <a href="#eras"><strong>{ERAS.length}</strong><span>eras to choose</span></a>
            <a href="#modes"><strong>{MODES.length}</strong><span>featured modes</span></a>
            <a href="#launcher"><strong>MAC + WIN</strong><span>desktop launcher</span></a>
          </div>
        </section>

        {/* --------------------------------------------------------- MARQUEE */}
        <div className="marquee" aria-hidden="true">
          <div className="marquee-track">
            {[0, 1].map((set) => (
              <div className="marquee-set" key={set}>
                {MARQUEE_ITEMS.map((item) => (
                  <span key={`${set}-${item}`}>
                    {item}
                    <svg viewBox="0 0 24 24" width="19" height="19" aria-hidden="true">
                      <path d="M12 1.5c.7 6 3.8 9.1 10 10.5-6.2 1.4-9.3 4.5-10 10.5-.7-6-3.8-9.1-10-10.5 6.2-1.4 9.3-4.5 10-10.5Z" fill="currentColor" />
                    </svg>
                  </span>
                ))}
              </div>
            ))}
          </div>
        </div>

        {/* ----------------------------------------------------------- MODES */}
        <section id="modes" className="section modes-section">
          <div className="section-head">
            <div>
              <span className="kicker">02 / Pick your drop</span>
              <h2>Eight modes.<br /><em>One button.</em></h2>
            </div>
            <div className="section-head-copy">
              <p>
                Every mode asks the local bridge to open the real Engine with its own pacing and signature twist.
                Pick a tile to set your preferred era, then choose its installed build in the real Engine.
              </p>
            </div>
          </div>
          <div className="modes-grid">
            {MODES.map((mode) => (
              <button key={mode.name} type="button" className="mode-card" onClick={() => startPlay(mode.era)}>
                <img src={`./art/modes/${mode.art}.jpg`} alt="" loading="lazy" />
                <span className="mode-card-shade" aria-hidden="true" />
                <span className="mode-card-copy">
                  <em>{mode.tag}</em>
                  <strong>{mode.name}</strong>
                </span>
                <span className="mode-card-play" aria-hidden="true"><Play size={14} fill="currentColor" /></span>
              </button>
            ))}
          </div>
        </section>

        {/* ------------------------------------------------------------ ERAS */}
        <section id="eras" className="section eras-section">
          <div className="section-head">
            <div>
              <span className="kicker">01 / The timeline</span>
              <h2>Fifteen eras.<br /><em>Zero filler.</em></h2>
            </div>
            <div className="section-head-copy">
              <p>
                Every drop from the very first landing to the finale is its own hand-tuned match. Pick a lane and the whole
                island changes with it — sky, loot, storm and one signature perk.
              </p>
              <div className="rail-controls">
                <button type="button" onClick={() => scrollRail(-1)} aria-label="Scroll eras left"><ChevronLeft size={18} /></button>
                <button type="button" onClick={() => scrollRail(1)} aria-label="Scroll eras right"><ChevronRight size={18} /></button>
              </div>
            </div>
          </div>

          <div className="era-rail" ref={railRef} role="tablist" aria-label="Choose an era">
            {ERAS.map((item) => (
              <button
                key={item.id}
                type="button"
                role="tab"
                aria-selected={item.id === era.id}
                className={`era-pill ${item.id === era.id ? 'active' : ''}`}
                style={{ ['--pill-accent' as string]: item.accent, ['--pill-secondary' as string]: item.accent2 }}
                onClick={() => setEraId(item.id)}
              >
                <span className="era-pill-top">
                  <span className="era-pill-code">{item.code}</span>
                  <span className="era-pill-label">{item.label}</span>
                </span>
                <strong>{item.name}</strong>
                <span className="era-pill-sub">{item.subtitle}</span>
                <i className="era-pill-bar" />
              </button>
            ))}
          </div>

          <div className="era-detail" key={era.id}>
            <div className="era-detail-stage">
              <EraStage era={era} />
            </div>
            <div className="era-detail-info">
              <span className="kicker" style={{ color: era.accent }}>{era.released} · {era.build}</span>
              <h3>{era.headline}</h3>
              <p>{era.description}</p>

              <div
                className="era-perk"
                style={{
                  borderColor: `${era.accent}4d`,
                  background: `linear-gradient(135deg, ${era.accent}18 0%, transparent 70%)`,
                }}
              >
                <span className="era-perk-icon" style={{ background: era.accent, color: '#0b0d0c' }}><Sparkles size={17} /></span>
                <div>
                  <span>Signature perk</span>
                  <strong>{era.perk.name}</strong>
                  <p>{era.perk.desc}</p>
                </div>
              </div>

              <div className="era-actions">
                <button type="button" className="btn btn-lime btn-lg" onClick={() => startPlay(era.id)}>
                  <Play size={17} fill="currentColor" /> Play {era.name} locally
                </button>
                <button
                  type="button"
                  className="btn btn-ghost-dark btn-lg"
                  onClick={() => {
                    const others = ERAS.filter((e) => e.id !== era.id);
                    selectEra(others[Math.floor(Math.random() * others.length)].id);
                  }}
                >
                  <Sparkles size={16} /> Shuffle era
                </button>
              </div>

              <div className="era-facts">
                <div><span>Map</span><strong>{era.mapName}</strong></div>
                <div><span>Lobby</span><strong>{era.bots} players</strong></div>
                <div><span>Loot</span><strong>{era.loot >= 1.5 ? 'Generous' : era.loot >= 1.2 ? 'Balanced+' : 'Classic'}</strong></div>
                <div><span>Storm</span><strong>×{era.storm.toFixed(2)}</strong></div>
              </div>
            </div>
          </div>
        </section>

        <LauncherSection />

        <FaqSection onFocus={() => setFocusOpen(true)} />

        {/* -------------------------------------------------------- FINAL CTA */}
        <section className="final-cta">
          <div className="final-cta-rings" aria-hidden="true">
            <span /><span /><span /><span />
            <div className="final-cta-mark"><BrandMark size={58} /></div>
          </div>
          <span className="kicker">06 / Your move</span>
          <h2>Ready to go <em>back?</em></h2>
          <p>Pick an era. Connect local play. Open the full Engine on your own device.</p>
          <div className="final-cta-actions">
            <button type="button" className="btn btn-lime btn-xl" onClick={() => startPlay(eraId)}>
              <Play size={19} fill="currentColor" /> Play {era.name} locally <ArrowRight size={18} />
            </button>
            <a className="btn btn-outline btn-xl" href="#eras"><RotateCcw size={17} /> Browse all 15 eras</a>
          </div>
          <div className="final-cta-meta">
            <span><ShieldCheck size={14} /> Native-approved pairing</span>
            <span><Zap size={14} /> GPU stream only as fallback</span>
            <span><Focus size={14} /> Focus Mode included</span>
          </div>
        </section>
      </main>

      <footer className="site-footer">
        <div className="footer-top">
          <div>
            <Brand />
            <p>Press play on the past.</p>
          </div>
          <div className="footer-cols">
            <div>
              <span>Play</span>
              <button type="button" onClick={() => startPlay(14)}>Nexus Rising</button>
              <button type="button" onClick={() => startPlay(0)}>First Light</button>
              <a href="#eras">All eras</a>
            </div>
            <div>
              <span>Desktop</span>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-arm64.dmg" download>macOS · Apple silicon</a>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-x64.dmg" download>macOS · Intel</a>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Setup-1.1.0.exe" download>Windows installer</a>
            </div>
            <div>
              <span>Study</span>
              <a href="#faq">Network guide</a>
              <a href="#faq">FAQ</a>
              <button type="button" onClick={() => setFocusOpen(true)}>Focus Mode <kbd>~</kbd></button>
            </div>
          </div>
        </div>
        <div className="footer-bottom">
          <span>© 2026 Rewynd. Independent project. Not affiliated with any game publisher. All trademarks are property of their respective owners.</span>
          <span className="footer-status">
            <CloudBadge />
            <i className="pulse-dot" /> Local first · no browser arena
          </span>
        </div>
      </footer>

      {focusOpen && <FocusDoc onClose={() => setFocusOpen(false)} />}
    </>
  );
}
