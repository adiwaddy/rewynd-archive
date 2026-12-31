import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ArrowRight, ArrowUpRight, ChevronLeft, ChevronRight, Download, Focus, Menu, Play, RotateCcw, ShieldCheck, Sparkles, Swords, Trophy, X, Zap,
} from 'lucide-react';
import { Brand, BrandMark } from './components/Brand';
import CloudPlay, { CloudBadge } from './components/CloudPlay';
import EraStage from './components/EraStage';
import FaqSection from './components/FaqSection';
import FocusDoc from './components/FocusDoc';
import GameShell from './components/GameShell';
import InsideSection from './components/InsideSection';
import LauncherSection from './components/LauncherSection';
import { DEFAULT_ERA_ID, ERAS, getEra } from './data/eras';
import { DEFAULT_PROFILE, formatNumber, loadProfile, saveProfile, type Profile } from './lib/profile';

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

/* The desktop launcher passes its local preferences into the arena so the
   callsign, sound, Focus Mode and chosen outfit stay in sync. */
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
  'No install', '15 eras', 'Focus Mode', 'Mac + Windows', 'Plays offline', 'Bot lobbies', 'One more drop', 'Built for the browser',
];

const MODES = [
  { name: 'Battle Royale', tag: 'Solo · 24 players', art: 'solo', era: 14 },
  { name: 'Siphon', tag: 'Fast fights · full heals', art: 'siphon', era: 9 },
  { name: '50 v 50', tag: 'Two teams · one island', art: 'fifty', era: 11 },
  { name: 'Galactus', tag: 'Season finale event', art: 'galactus', era: 13 },
  { name: 'Classic', tag: 'The original drop', art: 'classic', era: 0 },
  { name: 'Cyclone', tag: 'High-mobility arena', art: 'cyclone', era: 6 },
  { name: 'Disco Domination', tag: 'Capture the dance floors', art: 'disco', era: 12 },
  { name: 'The Combine', tag: 'Warm up · hit the range', art: 'combine', era: 3 },
];

const HERO_MODES = ['solo', 'siphon', 'fifty', 'galactus'];

export default function App({ onShowIndex, startCloudOnOpen = false }: { onShowIndex: () => void; startCloudOnOpen?: boolean }) {
  void startCloudOnOpen;
  const initialEra = useMemo(() => initialEraFromUrl(), []);
  const [eraId, setEraId] = useState(initialEra);
  const [gameEraId, setGameEraId] = useState<number | null>(() => (shouldAutoplay() ? initialEra : null));
  const [focusOpen, setFocusOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const [profile, setProfile] = useState<Profile>(() => loadInitialProfile());
  const [soundOn, setSoundOn] = useState<boolean>(() => loadInitialProfile().sound);
  const railRef = useRef<HTMLDivElement>(null);

  const era = getEra(eraId);
  const gameEra = gameEraId !== null ? getEra(gameEraId) : null;

  /* Keep career cards in sync whenever a match ends or settings change. */
  useEffect(() => {
    const onProfile = (event: Event) => {
      const detail = (event as CustomEvent<Profile>).detail;
      setProfile(detail ?? loadProfile());
    };
    window.addEventListener('rewynd:profile', onProfile);
    return () => window.removeEventListener('rewynd:profile', onProfile);
  }, []);

  /* Lock page scroll behind the arena and Focus Mode. */
  useEffect(() => {
    document.body.classList.toggle('no-scroll', gameEraId !== null || focusOpen);
    return () => document.body.classList.remove('no-scroll');
  }, [gameEraId, focusOpen]);

  /* Global Focus Mode hotkey. Inside a match, Esc is handled by GameShell. */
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
  }, [focusOpen, gameEraId]);

  useEffect(() => {
    if (!focusOpen) return;
    setMenuOpen(false);
  }, [focusOpen]);

  const startGame = useCallback((id: number) => {
    setEraId(id);
    setGameEraId(id);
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

  const exitGame = useCallback(() => {
    setGameEraId(null);
    setFocusOpen(false);
    try {
      const url = new URL(window.location.href);
      url.searchParams.delete('play');
      url.searchParams.delete('autoplay');
      window.history.replaceState(null, '', url);
    } catch {
      /* ignore */
    }
    window.setTimeout(() => {
      document.getElementById('eras')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }, 60);
  }, []);

  const changeGameEra = useCallback((id: number) => {
    const next = Math.max(0, Math.min(ERAS.length - 1, id));
    setEraId(next);
    setGameEraId(next);
    try {
      const url = new URL(window.location.href);
      url.searchParams.set('era', String(next));
      window.history.replaceState(null, '', url);
    } catch {
      /* ignore */
    }
  }, []);

  const toggleMute = useCallback(() => {
    setSoundOn((prev) => {
      const next = !prev;
      const latest = loadProfile();
      saveProfile({ ...latest, sound: next });
      return next;
    });
  }, []);

  const resetCareer = useCallback(() => {
    if (!window.confirm('Reset all Rewynd career progress on this device?')) return;
    saveProfile({ ...DEFAULT_PROFILE, sound: soundOn });
    setProfile(loadProfile());
  }, [soundOn]);

  const scrollRail = (dir: number) => {
    railRef.current?.scrollBy({ left: dir * 460, behavior: 'smooth' });
  };

  const selectEra = (id: number) => {
    setEraId(id);
  };

  const scrollToErasAndSelect = (id: number) => {
    setEraId(id);
    window.setTimeout(() => document.getElementById('eras')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 40);
  };

  const roomLabel = `${era.bots - 1} rivals`;

  return (
    <>
      <a className="skip-link" href="#top">Skip to content</a>

      <header className="site-header">
        <div className="header-inner">
          <Brand />
          <nav className={`site-nav ${menuOpen ? 'open' : ''}`} aria-label="Primary">
            <a href="#play" onClick={() => setMenuOpen(false)}>Play</a>
            <a href="#eras" onClick={() => setMenuOpen(false)}>Eras</a>
            <a href="#launcher" onClick={() => setMenuOpen(false)}>Launcher</a>
            <a href="#career" onClick={() => setMenuOpen(false)}>Career</a>
            <a href="#faq" onClick={() => setMenuOpen(false)}>FAQ</a>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); onShowIndex(); }}>Index</button>
            <button type="button" className="nav-focus" onClick={() => { setMenuOpen(false); setFocusOpen(true); }}>
              <Focus size={14} /> Focus <kbd>~</kbd>
            </button>
          </nav>
          <div className="header-actions">
            <button type="button" className="btn btn-lime btn-small header-play" onClick={() => startGame(eraId)}>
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
                Fifteen defining eras of battle royale, rebuilt for the browser. Land, loot, build and outlast the storm
                in under five seconds — no download, no account, no waiting.
              </p>
              <div className="hero-actions">
                <button type="button" className="btn btn-lime btn-xl" onClick={() => startGame(eraId)}>
                  <Play size={19} fill="currentColor" />
                  <span>Play free in browser</span>
                  <span className="btn-arrow"><ArrowUpRight size={18} /></span>
                </button>
                <a className="btn btn-outline btn-xl" href="#launcher">
                  <Download size={18} /> Get the launcher
                </a>
              </div>
              <CloudPlay
                eraId={eraId}
                eraName={era.name}
                playerName={profile.callsign}
                onFallback={() => startGame(eraId)}
              />
              <div className="hero-proof">
                <div><strong>5 sec</strong><span>to first drop</span></div>
                <div><strong>15</strong><span>playable eras</span></div>
                <div><strong>0</strong><span>accounts needed</span></div>
                <div><strong>100%</strong><span>free, forever</span></div>
              </div>
            </div>

            <div className="hero-visual-console">
              <div className="hero-season-badge">
                <span>ERA {String(era.id + 1).padStart(2, '0')} / {ERAS.length}</span>
                <strong>{era.build}</strong>
              </div>
              <button type="button" className="hero-feature-tile" onClick={() => startGame(eraId)}>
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
                  <button key={art} type="button" onClick={() => startGame(eraId)} aria-label={`Play ${era.name}`}>
                    <img src={`./art/modes/${art}.jpg`} alt="" />
                  </button>
                ))}
              </div>
            </div>
          </div>
          <div className="hero-live-strip">
            <button type="button" onClick={() => startGame(eraId)}><strong className="good">PLAY</strong><span>drop into {era.name}</span></button>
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
                Every mode opens straight into the arena with its own pacing, loot rhythm and signature twist. Pick a tile
                and the island starts loading.
              </p>
            </div>
          </div>
          <div className="modes-grid">
            {MODES.map((mode) => (
              <button key={mode.name} type="button" className="mode-card" onClick={() => startGame(mode.era)}>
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
                <button type="button" className="btn btn-lime btn-lg" onClick={() => startGame(era.id)}>
                  <Play size={17} fill="currentColor" /> Play {era.name} now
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

        <InsideSection
          profile={profile}
          onPlay={() => startGame(eraId)}
          onFocus={() => setFocusOpen(true)}
          onSelectEra={scrollToErasAndSelect}
          onResetCareer={resetCareer}
        />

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
          <p>Pick an era. Five seconds. No install. The storm is already forming.</p>
          <div className="final-cta-actions">
            <button type="button" className="btn btn-lime btn-xl" onClick={() => startGame(eraId)}>
              <Play size={19} fill="currentColor" /> Play {era.name} now <ArrowRight size={18} />
            </button>
            <a className="btn btn-outline btn-xl" href="#eras"><RotateCcw size={17} /> Browse all 15 eras</a>
          </div>
          <div className="final-cta-meta">
            <span><ShieldCheck size={14} /> No account</span>
            <span><Zap size={14} /> Instant load</span>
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
              <button type="button" onClick={() => startGame(14)}>Nexus Rising</button>
              <button type="button" onClick={() => startGame(0)}>First Light</button>
              <a href="#eras">All eras</a>
            </div>
            <div>
              <span>Desktop</span>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-arm64.dmg" download>macOS · Apple silicon</a>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-1.1.0-x64.dmg" download>macOS · Intel</a>
              <a href="https://github.com/adiwaddy/rewynd-archive/releases/download/v1.1.0/Rewynd-Setup-1.1.0.exe" download>Windows installer</a>
            </div>
            <div>
              <span>Archive</span>
              <a href="#career">Career</a>
              <a href="#faq">FAQ</a>
              <button type="button" onClick={() => setFocusOpen(true)}>Focus Mode <kbd>~</kbd></button>
            </div>
          </div>
        </div>
        <div className="footer-bottom">
          <span>© 2026 Rewynd. Independent project. Not affiliated with any game publisher. All trademarks are property of their respective owners.</span>
          <span className="footer-status">
            <CloudBadge />
            <i className="pulse-dot" /> All 15 eras online
          </span>
        </div>
      </footer>

      {gameEra && (
        <GameShell
          key={gameEra.id}
          era={gameEra}
          focusOpen={focusOpen}
          setFocusOpen={setFocusOpen}
          onExit={exitGame}
          onChangeEra={changeGameEra}
          soundOn={soundOn}
          onToggleMute={toggleMute}
        />
      )}

      {focusOpen && <FocusDoc onClose={() => setFocusOpen(false)} />}
    </>
  );
}
