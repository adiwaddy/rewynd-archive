import {
  BookOpen, Check, Crosshair, Focus, Hammer, Layers, ShieldCheck, Sparkles, Swords, Target, Trophy, Users, WifiOff, Wind,
} from 'lucide-react';
import { ERAS, eraSkinUrl } from '../data/eras';
import type { Profile } from '../lib/profile';
import CareerCard from './CareerCard';

interface Props {
  profile: Profile;
  onPlay: () => void;
  onFocus: () => void;
  onSelectEra: (id: number) => void;
  onResetCareer: () => void;
}

const FEATURES = [
  { icon: Users, title: 'Bot lobbies', copy: 'Every drop is full. Rivals loot, rotate and fight each other.' },
  { icon: Wind, title: 'Six storm phases', copy: 'A shrinking ring that never lets the match stall out.' },
  { icon: Crosshair, title: 'Loot & rarity', copy: 'Chests, three weapon classes and four rarity tiers.' },
  { icon: Hammer, title: 'Build & harvest', copy: 'Chop trees for wood, drop walls, break the enemy’s cover.' },
  { icon: Sparkles, title: 'Fifteen era perks', copy: 'Low gravity, rift hops, overclocked fire and more.' },
  { icon: Trophy, title: 'Instant rematch', copy: 'One click and you are back in the sky. No queue, ever.' },
];

const SCHOOL_POINTS = [
  'Core fonts, art and audio are served with the site',
  'Browser play remains available when cloud services are not',
  'Loaded content can be cached for offline use, browser permitting',
  'Study-note overlay on a single key press',
];

export default function InsideSection({ profile, onPlay, onFocus, onSelectEra, onResetCareer }: Props) {
  return (
    <section id="play" className="section inside-section">
      <div className="section-head on-light">
        <div>
          <span className="kicker">02 / Inside every drop</span>
          <h2>A real match.<br /><em>In a tab.</em></h2>
        </div>
        <div className="section-head-copy">
          <p>
            Not a trailer. Not a clicker. A complete third-person battle royale built for the browser — with a full match
            loop, real stakes and enough surprises to make “one more drop” dangerous.
          </p>
          <button type="button" className="text-link" onClick={onPlay}>
            <span>Drop into {profile.callsign === 'Drifter-01' ? 'the island' : 'your island'}</span>
            <Target size={16} />
          </button>
        </div>
      </div>

      <div className="bento-grid">
        <article className="bento-main">
          <div className="bento-main-copy">
            <span className="kicker lime">The complete loop</span>
            <h3>Land. Loot. Build. <em>Outlast.</em></h3>
            <p>
              Skydive onto the island of each era, crack open glowing chests, pick your fights and let the storm do the
              rest. Last one standing takes the era.
            </p>
          </div>
          <div className="bento-features">
            {FEATURES.map(({ icon: Icon, title, copy }) => (
              <div key={title} className="bento-feature">
                <span className="bento-feature-icon"><Icon size={17} /></span>
                <div>
                  <strong>{title}</strong>
                  <p>{copy}</p>
                </div>
              </div>
            ))}
          </div>
          <div className="bento-shot">
            <img src="./game-preview.png" alt="Rewynd browser arena mid-match, showing the island, storm ring and HUD" loading="lazy" />
            <div className="bento-shot-overlay">
              <span><span className="live-dot" /> Captured in-browser</span>
              <span>Era 14 · Nexus Rising</span>
            </div>
          </div>
          <div className="bento-main-foot">
            <div><Swords size={15} /><span><strong>3</strong> weapon classes</span></div>
            <div><Layers size={15} /><span><strong>6</strong> storm phases</span></div>
            <div><Target size={15} /><span><strong>15</strong> playable eras</span></div>
            <button type="button" className="btn btn-lime" onClick={onPlay}>Play free now</button>
          </div>
        </article>

        <article className="bento-card bento-focus">
          <div className="focus-float" aria-hidden="true">
            <div className="focus-doc-mini">
              <span>REWYND ACADEMIC ARCHIVE</span>
              <strong>Study Note 04</strong>
              <h4>Rewind Theory: Why the Past Feels Closer Than It Is</h4>
              <i /><i /><i /><i /><i />
            </div>
            <div className="focus-keycap">~</div>
          </div>
          <div className="bento-focus-copy">
            <span className="kicker on-lime"><Focus size={13} /> Focus Mode</span>
            <h3>The boss key,<br />but make it <em>academic.</em></h3>
            <p>
              One tap swaps the arena for a very convincing study note. Switch tabs and it pauses; come back and it hands
              you the notes.
            </p>
            <button type="button" className="btn btn-ink" onClick={onFocus}>
              <BookOpen size={16} /> Try Focus Mode <kbd>~</kbd>
            </button>
          </div>
        </article>

        <article className="bento-card bento-school">
          <div className="bento-school-head">
            <span className="kicker lime"><ShieldCheck size={13} /> Network-aware design</span>
            <span className="school-badge"><WifiOff size={13} /> Offline caching</span>
          </div>
          <h3>Practical fallbacks.<br /><em>No connectivity promises.</em></h3>
          <div className="school-points">
            {SCHOOL_POINTS.map((point) => (
              <div key={point}><span><Check size={13} /></span>{point}</div>
            ))}
          </div>
          <div className="school-url" aria-hidden="true">
            <span className="url-dots"><i /><i /><i /></span>
            <span className="url-lock"><ShieldCheck size={12} /></span>
            <span className="url-text">rewynd / study-workspace</span>
            <span className="url-tag">PWA</span>
          </div>
        </article>

        <CareerCard profile={profile} onSelectEra={onSelectEra} onReset={onResetCareer} />

        <article className="bento-card bento-locker">
          <div className="locker-head">
            <div>
              <span className="kicker lime"><Sparkles size={13} /> The locker</span>
              <h3>One icon per era.<br /><em>Pick your drop.</em></h3>
            </div>
            <p>
              Fifteen era-defining outfits, one for every stop on the timeline. Pick a look and jump straight into its
              era — every outfit is already unlocked.
            </p>
          </div>
          <div className="locker-grid">
            {ERAS.map((item) => (
              <button
                key={item.id}
                type="button"
                className="locker-item"
                style={{ ['--locker-accent' as string]: item.accent, ['--locker-accent2' as string]: item.accent2 }}
                onClick={() => onSelectEra(item.id)}
                aria-label={`Play ${item.label}: ${item.name}`}
              >
                <span className="locker-glow" aria-hidden="true" />
                <img src={eraSkinUrl(item)} alt={`${item.label} outfit`} loading="lazy" decoding="async" />
                <span className="locker-meta">
                  <strong>{item.label}</strong>
                  <em>{item.name}</em>
                </span>
              </button>
            ))}
          </div>
        </article>
      </div>
    </section>
  );
}
