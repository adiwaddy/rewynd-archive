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
import { DEFAULT_ERA_ID, ERAS, getEra, getSeasonPackage } from './data/eras';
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
  'One real Engine', 'One full season', 'Season library', 'Download / Play', 'Locker', 'Local + GPU', 'Capability checked', 'No substitutes',
];

export default function App({ onShowIndex }: { onShowIndex: () => void }) {
  const initialEra = useMemo(() => initialEraFromUrl(), []);
  const [eraId, setEraId] = useState(initialEra);
  const [, setSeasonRevision] = useState(0);
  const [playRequest, setPlayRequest] = useState(() => (shouldAutoplay() ? 1 : 0));
  const [focusOpen, setFocusOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const [profile, setProfile] = useState<Profile>(() => loadInitialProfile());
  const railRef = useRef<HTMLDivElement>(null);

  const era = getEra(eraId);
  const seasonPackage = getSeasonPackage(era.id);

  /* Keep the local callsign and preferences in sync when profile settings change. */
  useEffect(() => {
    const onProfile = (event: Event) => {
      const detail = (event as CustomEvent<Profile>).detail;
      setProfile(detail ?? loadProfile());
    };
    window.addEventListener('rewynd:profile', onProfile);
    return () => window.removeEventListener('rewynd:profile', onProfile);
  }, []);

  /* Remote season metadata is optional and never blocks the public first render. */
  useEffect(() => {
    const update = () => setSeasonRevision((revision) => revision + 1);
    window.addEventListener('rewynd:seasons', update);
    return () => window.removeEventListener('rewynd:seasons', update);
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

  useEffect(() => {
    if (!menuOpen) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      event.preventDefault();
      setMenuOpen(false);
      document.querySelector<HTMLButtonElement>('.menu-toggle')?.focus();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [menuOpen]);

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

  return (
    <>
      <a className="skip-link" href="#top">Skip to content</a>

      <header className="site-header">
        <div className="header-inner">
          <Brand />
          <nav id="site-nav" className={`site-nav ${menuOpen ? 'open' : ''}`} aria-label="Primary">
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); startPlay(eraId); }}>Play</button>
            <a href="#eras" onClick={() => setMenuOpen(false)}>Season</a>
            <a href="#launcher" onClick={() => setMenuOpen(false)}>Download / Play</a>
            <a href="#locker" onClick={() => setMenuOpen(false)}>Locker</a>
            <a href="#faq" onClick={() => setMenuOpen(false)}>FAQ</a>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); onShowIndex(); }}>Study</button>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); setFocusOpen(true); }}>
              <Focus size={14} /> Focus <kbd>~</kbd>
            </button>
          </nav>
          <div className="header-actions">
            <button type="button" className="btn btn-lime btn-small header-play" onClick={() => startPlay(eraId)}>
              <Play size={14} fill="currentColor" /> {seasonPackage ? 'Download / Play' : 'Play installed build'}
            </button>
            <button
              type="button"
              className="menu-toggle"
              aria-label={menuOpen ? 'Close menu' : 'Open menu'}
              aria-expanded={menuOpen}
              aria-controls="site-nav"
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
                <span className="pulse-dot" /> Season library · one full-season install
              </div>
              <h1>{era.label}</h1>
              <p className="hero-tagline">{era.name} · {era.subtitle}</p>
              <p className="hero-sub">
                {seasonPackage
                  ? `${seasonPackage.version} / CL-${seasonPackage.changelist} is the packaged full-season build. Download it through the real Launcher, then Play or open Locker. GPU streaming is an explicit fallback only when a runner is available.`
                  : 'No full-season download is offered for this era. An exact installed build can still open through the real local Engine; unknown or missing builds fail closed in the Launcher.'}
              </p>
              <CloudPlay
                eraId={eraId}
                eraName={era.label}
                playerName={profile.callsign}
                launchRequest={playRequest}
              />
              <div className="hero-actions hero-secondary-actions">
                <a className="btn btn-ghost-dark btn-lg" href="#launcher">
                  <Download size={17} /> Get the launcher
                </a>
              </div>
              <div className="hero-proof">
                <div><strong>HOME</strong><span>one season library</span></div>
                <div><strong>1</strong><span>full season per install</span></div>
                <div><strong>{seasonPackage ? 'PLAY' : 'REFERENCE'}</strong><span>{seasonPackage ? 'local or GPU Engine' : 'not packaged'}</span></div>
                <div><strong>LOCKER</strong><span>local outfit choices</span></div>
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
                  <em>{seasonPackage ? 'Selected full season' : 'Reference only · not packaged'}</em>
                  <strong>{era.label}</strong>
                  <span>{seasonPackage ? `${era.build} · capabilities checked before Play` : 'No download offered · exact installed builds can still Play'}</span>
                </span>
                <span className="hero-feature-play" aria-hidden="true"><Play size={20} fill="currentColor" /></span>
              </button>
            </div>
          </div>
          <div className="hero-live-strip">
            <button type="button" onClick={() => startPlay(eraId)}>
              <strong className="good">{seasonPackage ? 'PLAY' : 'REFERENCE'}</strong>
              <span>{seasonPackage ? `download or open ${era.label}` : 'not packaged · open an exact installed build'}</span>
            </button>
            <a href="#eras"><strong>{ERAS.length}</strong><span>season references</span></a>
            <a href="#locker"><strong>LOCKER</strong><span>local outfit choices</span></a>
            <a href="#launcher"><strong>MAC + WIN</strong><span>full-season installer</span></a>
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

        {/* ------------------------------------------------------------ ERAS */}
        <section id="eras" className="section eras-section">
          <div className="section-head">
            <div>
              <span className="kicker">01 / Season</span>
              <h2>Choose a season.<br /><em>Install the real build.</em></h2>
            </div>
            <div className="section-head-copy">
              <p>
                Era 12 (12.61 / CL-13498980) and era 14 (14.60 / CL-14786821) offer full-season packages.
                All other eras are reference only and clearly marked Not packaged; no download is implied or offered.
              </p>
              <div className="rail-controls">
                <button type="button" onClick={() => scrollRail(-1)} aria-label="Scroll eras left"><ChevronLeft size={18} /></button>
                <button type="button" onClick={() => scrollRail(1)} aria-label="Scroll eras right"><ChevronRight size={18} /></button>
              </div>
            </div>
          </div>

          <div className="era-rail" ref={railRef} role="tablist" aria-label="Choose a season">
            {ERAS.map((item, index) => (
              <button
                key={item.id}
                id={`era-tab-${item.id}`}
                type="button"
                role="tab"
                aria-selected={item.id === era.id}
                aria-controls="era-panel"
                tabIndex={item.id === era.id ? 0 : -1}
                className={`era-pill ${item.id === era.id ? 'active' : ''}`}
                style={{ ['--pill-accent' as string]: item.accent, ['--pill-secondary' as string]: item.accent2 }}
                onClick={() => { setEraId(item.id); setPlayRequest(0); }}
                onKeyDown={(event) => {
                  let nextIndex: number | null = null;
                  if (event.key === 'ArrowRight') nextIndex = (index + 1) % ERAS.length;
                  else if (event.key === 'ArrowLeft') nextIndex = (index - 1 + ERAS.length) % ERAS.length;
                  else if (event.key === 'Home') nextIndex = 0;
                  else if (event.key === 'End') nextIndex = ERAS.length - 1;
                  if (nextIndex === null) return;
                  event.preventDefault();
                  const next = ERAS[nextIndex];
                  setEraId(next.id);
                  document.getElementById(`era-tab-${next.id}`)?.focus();
                }}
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

          <div className="era-detail" id="era-panel" role="tabpanel" aria-labelledby={`era-tab-${era.id}`} key={era.id}>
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
                  <span>{seasonPackage ? 'Real Engine package' : 'Season reference'}</span>
                  <strong>{seasonPackage ? `${seasonPackage.version} · one full-season install` : 'Reference only · not packaged'}</strong>
                  <p>{seasonPackage
                    ? 'Download this complete season, then Play or open Locker. The selected build’s real capabilities are checked before launch.'
                    : 'No full-season download is offered. An exact installed build can still open through the real local Engine.'}</p>
                </div>
              </div>

              <div className="era-actions">
                <button type="button" className="btn btn-lime btn-lg" onClick={() => startPlay(era.id)}>
                  <Play size={17} fill="currentColor" /> {seasonPackage ? `Download / Play ${era.label}` : `Play installed ${era.label}`}
                </button>
              </div>

              <div className="era-facts">
                <div><span>Chapter</span><strong>{era.chapter}</strong></div>
                <div><span>Season</span><strong>{era.season}</strong></div>
                <div><span>Build</span><strong>{era.build}</strong></div>
                <div><span>Install</span><strong>{seasonPackage ? 'Packaged full season' : 'Reference only'}</strong></div>
              </div>
            </div>
          </div>
        </section>

        {/* -------------------------------------------------- CURATION */}
        <section id="modes" className="section modes-section">
          <div className="section-head">
            <div>
              <span className="kicker">02 / Curated by capability</span>
              <h2>Best of the season.<br /><em>Only in the real Engine.</em></h2>
            </div>
            <div className="section-head-copy">
              <p>
                Battle Royale, Arena and tournament availability follows the selected Engine build’s capability report.
                Best-of-season live events, including Thanos, are offered only when the exact real build and playlist
                support them. Nothing is simulated as a separate browser game.
              </p>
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
          <span className="kicker">05 / Your move</span>
          <h2>Ready to go <em>back?</em></h2>
          <p>Choose one full season. Download or Play the real Engine, then open Locker.</p>
          <div className="final-cta-actions">
            <button type="button" className="btn btn-lime btn-xl" onClick={() => startPlay(eraId)}>
              <Play size={19} fill="currentColor" /> {seasonPackage ? `Download / Play ${era.label}` : `Play installed ${era.label}`} <ArrowRight size={18} />
            </button>
            <a className="btn btn-outline btn-xl" href="#eras"><RotateCcw size={17} /> Browse season references</a>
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
              <button type="button" onClick={() => startPlay(14)}>Chapter 2 Season 4</button>
              <button type="button" onClick={() => { setEraId(0); setPlayRequest(0); }}>Pre-season · reference only</button>
              <a href="#eras">All season references</a>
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
            <i className="pulse-dot" /> One real Engine · local + GPU paths
          </span>
        </div>
      </footer>

      {focusOpen && <FocusDoc onClose={() => setFocusOpen(false)} />}
    </>
  );
}
