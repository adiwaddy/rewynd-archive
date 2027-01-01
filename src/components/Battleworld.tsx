import { useEffect, useRef, useState } from 'react';
import {
  ArrowRight, Backpack, Crosshair, Crown, Gem, Heart, HelpCircle, Keyboard, Map as MapIcon,
  Mouse, PackageOpen, Play, RotateCcw, Shield, Sparkles, Target, Trophy, Users, Volume2, X,
} from 'lucide-react';
import { BattleworldGame, MAP_MARKERS } from '../game/BattleworldGame';
import type { GameSnapshot, MapMarker } from '../game/types';
import '../game/battleworld.css';

const INITIAL_SNAPSHOT: GameSnapshot = {
  status: 'ready', health: 100, shield: 75, healthMax: 100, shieldMax: 100, level: 1,
  eliminations: 0, killsToLevel: 3, weapons: [], selectedWeapon: 0, interaction: '', objective: 'Defeat the God Emperor',
  objectiveProgress: 0, doomHealth: 1500, doomActive: false, doomPhase: 1, heraldHealth: 450,
  heraldActive: false, commanderHealth: 550, commanderActive: false, feed: [], notification: '',
  notificationId: 0, bossDefeated: 0, defeatedIds: [], openedCaches: 0, totalCaches: 14,
  playerX: 0, playerZ: 78, playerYaw: 0, playerHealthChanged: 0, gameTime: 0,
};

const ISLAND_PATH = 'M -5,-118 C 28,-121 58,-110 85,-98 C 111,-85 119,-57 113,-32 C 126,-8 117,23 109,43 C 117,73 91,102 62,113 C 33,124 3,115 -20,119 C -50,120 -83,108 -105,87 C -123,61 -111,34 -118,5 C -113,-28 -119,-56 -99,-80 C -75,-111 -40,-112 -5,-118 Z';

function DoomSigil({ small = false }: { small?: boolean }) {
  return (
    <svg className={`doom-sigil ${small ? 'small' : ''}`} viewBox="0 0 100 100" aria-hidden="true">
      <path d="M50 5 88 20 79 70 50 95 21 70 12 20Z" fill="none" stroke="currentColor" strokeWidth="4" />
      <path d="M28 25h44l-8 45-14 12-14-12Z" fill="currentColor" opacity=".16" />
      <path d="M31 36h38M38 22v56M62 22v56M30 62h40M38 78l12 9 12-9" fill="none" stroke="currentColor" strokeWidth="3" />
      <path d="m31 48 11 4M69 48l-11 4" stroke="#8dff80" strokeWidth="4" />
    </svg>
  );
}

function IslandMap({ snapshot, detailed = false, onMarker }: { snapshot: GameSnapshot; detailed?: boolean; onMarker?: (id: string) => void }) {
  const markers = MAP_MARKERS;
  return (
    <svg className={`island-map ${detailed ? 'detailed' : ''}`} viewBox="-132 -132 264 264" role="img" aria-label="Battleworld island map">
      <defs>
        <linearGradient id="oceanGradient" x1="0" y1="0" x2="1" y2="1"><stop stopColor="#427d95" /><stop offset="1" stopColor="#24576f" /></linearGradient>
        <linearGradient id="landGradient" x1="0" y1="0" x2=".8" y2="1"><stop stopColor="#a6b887" /><stop offset=".48" stopColor="#8ba872" /><stop offset="1" stopColor="#b0a572" /></linearGradient>
        <filter id="landShadow"><feDropShadow dx="0" dy="4" stdDeviation="3" floodColor="#123848" floodOpacity=".5" /></filter>
        <filter id="labelShadow"><feDropShadow dx="0" dy="1" stdDeviation="1" floodColor="#17332a" floodOpacity=".8" /></filter>
      </defs>
      {detailed && <rect x="-132" y="-132" width="264" height="264" fill="url(#oceanGradient)" />}
      <path d={ISLAND_PATH} fill="#9ed0c8" stroke="#bce8db" strokeWidth="7" strokeLinejoin="round" filter="url(#landShadow)" />
      <path d={ISLAND_PATH} fill="url(#landGradient)" stroke="#d1d7a7" strokeWidth="1.4" strokeLinejoin="round" />
      <path d="M-98-73C-64-105-31-106 0-116L19-111-4-88-31-92-53-67-76-61Z" fill="#dce2d0" opacity=".95" />
      <path d="M-112 48C-92 50-70 65-61 99-78 102-95 91-106 77Z" fill="#b89d66" />
      <path d="M58 14C89 22 107 41 108 68L87 94 70 91 73 61 48 45Z" fill="#a58e5a" opacity=".7" />
      <path d="M-14-116C-16-81-9-53-11-24S8 9 5 37 22 74 16 117" fill="none" stroke="#65a7b3" strokeWidth="5" />
      <path d="M-11-24C-47-15-59-3-91-4" fill="none" stroke="#65a7b3" strokeWidth="3" />
      <path d="M7 42C40 32 58 21 84 18" fill="none" stroke="#65a7b3" strokeWidth="3" />
      <path d="M-55-28 0 1 52 29 56 30 95 65" fill="none" stroke="#d7d0ab" strokeWidth="2" />
      <path d="M0 77V2L-54-30" fill="none" stroke="#d7d0ab" strokeWidth="2.3" />
      <path d="M-5 0-7-66M0 5-72 45M4 6 62 59" fill="none" stroke="#d7d0ab" strokeWidth="1.8" />
      <circle cx="0" cy="-5" r="25" fill="#6d7b66" stroke="#596b57" strokeWidth="2" />
      <circle cx="0" cy="-5" r="18" fill="#5d7969" stroke="#a0c287" strokeWidth="2" />
      <circle cx="0" cy="-5" r="9" fill="#6a5476" />
      <path d="M0-70V-5M0 77V-5" stroke="#cfcaa5" strokeWidth="1.4" />
      {detailed && (
        <>
          {Array.from({ length: 11 }, (_, i) => <text key={`row-${i}`} x={-120 + i * 24} y="-124" className="map-coordinate">{String.fromCharCode(65 + i)}</text>)}
          {Array.from({ length: 11 }, (_, i) => <text key={`col-${i}`} x="-126" y={-112 + i * 24} className="map-coordinate">{i + 1}</text>)}
          <path d="M-120-120H120M-120-96H120M-120-72H120M-120-48H120M-120-24H120M-120 0H120M-120 24H120M-120 48H120M-120 72H120M-120 96H120" className="map-grid-line" />
          <path d="M-120-120V120M-96-120V120M-72-120V120M-48-120V120M-24-120V120M0-120V120M24-120V120M48-120V120M72-120V120M96-120V120M120-120V120" className="map-grid-line" />
        </>
      )}
      {markers.map((marker) => {
        const defeated = snapshot.defeatedIds.includes(marker.id);
        return (
          <g
            key={marker.id}
            className={`map-poi ${marker.kind} ${defeated ? 'defeated' : ''}`}
            transform={`translate(${marker.x} ${marker.z})`}
            onClick={() => onMarker?.(marker.id)}
            role={onMarker ? 'button' : undefined}
            tabIndex={onMarker ? 0 : undefined}
            onKeyDown={(event) => { if (event.key === 'Enter') onMarker?.(marker.id); }}
          >
            <circle r={marker.kind === 'boss' ? 4.5 : 3.3} fill={marker.color} stroke="#edf6cf" strokeWidth="1.2" />
            {marker.kind === 'boss' && <circle r="7.3" fill="none" stroke={marker.color} strokeWidth=".6" opacity=".65" />}
            {defeated && <path d="m-3-3 6 6m0-6-6 6" stroke="#fff" strokeWidth="1.2" />}
            {detailed && <text y={marker.kind === 'boss' ? -9 : 7} className="map-label">{marker.label}</text>}
          </g>
        );
      })}
      <g className="map-player" transform={`translate(${snapshot.playerX} ${snapshot.playerZ}) rotate(${-snapshot.playerYaw * 180 / Math.PI})`}>
        <circle r="3.8" fill="#fff" stroke="#1c3f37" strokeWidth="1.1" />
        <path d="M0-7 4.5 1 0-1-4.5 1Z" fill="#fff" stroke="#2e5349" strokeWidth=".8" />
      </g>
    </svg>
  );
}

function BossBars({ snapshot }: { snapshot: GameSnapshot }) {
  const doomVisible = snapshot.doomActive && !snapshot.defeatedIds.includes('doom');
  const heraldVisible = snapshot.heraldActive && !snapshot.defeatedIds.includes('herald');
  const commanderVisible = snapshot.commanderActive && !snapshot.defeatedIds.includes('commander');
  if (!doomVisible && !heraldVisible && !commanderVisible) return null;
  return (
    <div className="boss-stack">
      {doomVisible && (
        <div className="boss-bar-wrap doom-boss">
          <div className="boss-title"><Crown size={17} /><strong>GOD EMPEROR DOOM</strong><span>PHASE {snapshot.doomPhase}</span></div>
          <div className="boss-bar"><span style={{ width: `${snapshot.doomHealth / 15}%` }} /></div>
          <div className="boss-caption"><span>THE REIGN OF DOOM</span><span>{Math.ceil(snapshot.doomHealth)} / 1500</span></div>
        </div>
      )}
      {heraldVisible && !doomVisible && (
        <div className="boss-bar-wrap herald-boss">
          <div className="boss-title"><Sparkles size={16} /><strong>THE HERALD</strong><span>CELESTIAL FALL</span></div>
          <div className="boss-bar"><span style={{ width: `${snapshot.heraldHealth / 4.5}%` }} /></div>
        </div>
      )}
      {commanderVisible && !doomVisible && !heraldVisible && (
        <div className="boss-bar-wrap commander-boss">
          <div className="boss-title"><Shield size={16} /><strong>DOOM COMMANDER</strong><span>ELITE GUARD</span></div>
          <div className="boss-bar"><span style={{ width: `${snapshot.commanderHealth / 5.5}%` }} /></div>
        </div>
      )}
    </div>
  );
}

function HUD({ snapshot, onControls }: { snapshot: GameSnapshot; onControls: () => void }) {
  return (
    <div className="game-hud">
      <div className="hud-brand">
        <DoomSigil small />
        <div><strong>BATTLEWORLD</strong><span>CHAPTER 2 · DOOMSDAY</span></div>
      </div>
      <div className="hud-compass" aria-hidden="true">
        <span>285</span><span>300</span><i /><span>NW</span><i /><span>330</span><i /><strong>N</strong><i /><span>30</span><i /><span>NE</span><i /><span>60</span><span>75</span>
        <b />
      </div>
      <div className="hud-top-actions"><button type="button" onClick={onControls}><HelpCircle size={16} /> Controls</button><button type="button" onClick={() => window.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyM' }))}><MapIcon size={16} /> Map <kbd>M</kbd></button></div>
      <div className="hud-match"><span className="status-dot" /><strong>BATTLE ROYALE</strong><span>SOLO · 24 PLAYERS</span></div>
      <div className="hud-quest">
        <span className="eyebrow"><Crown size={12} /> WORLD EVENT</span>
        <strong>THE REIGN OF DOOM</strong>
        <div className="quest-progress"><span style={{ width: `${Math.min(100, snapshot.bossDefeated / 3 * 100)}%` }} /></div>
        <p>Defeat the God Emperor<br /><span>Optional: Defeat the 2 heralds</span></p>
      </div>
      <div className="hud-minimap">
        <IslandMap snapshot={snapshot} />
        <div className="minimap-meta"><span>DOOMSTADT</span><span><kbd>M</kbd> MAP</span></div>
      </div>
      <div className="hud-feed">{snapshot.feed.slice(0, 3).map((item, index) => <span key={`${item}-${index}`}><Crosshair size={11} />{item}</span>)}</div>
      <div className="crosshair"><i /><i /><i /><i /><span /></div>
      {snapshot.interaction && <div className="interaction-prompt"><kbd>E</kbd><strong>{snapshot.interaction}</strong></div>}
      <div className="hud-vitals">
        <div className="level-chip"><span>{snapshot.level}</span></div>
        <div className="vital-row shield-row"><Shield size={20} /><div><span style={{ width: `${snapshot.shield}%` }} /><strong>{Math.ceil(snapshot.shield)}</strong></div><Shield size={15} /></div>
        <div className="vital-row health-row"><Heart size={20} /><div><span style={{ width: `${snapshot.health}%` }} /><strong>{Math.ceil(snapshot.health)}</strong></div><Heart size={15} /></div>
      </div>
      <div className="hud-objective"><Target size={16} /><div><span>OBJECTIVE</span><strong>{snapshot.objective}</strong><p>{snapshot.bossDefeated} / 3 bosses · {snapshot.eliminations} eliminations</p></div></div>
      <div className="hud-inventory">
        {snapshot.weapons.map((weapon, index) => (
          <div key={weapon.id} className={`inventory-slot ${weapon.selected ? 'selected' : ''}`} style={{ '--rarity': weapon.rarityColor } as React.CSSProperties}>
            <kbd>{index + 1}</kbd><div className={`weapon-icon weapon-${index}`}><i /><i /><i /></div><span>{weapon.shortName}</span>
          </div>
        ))}
      </div>
      <div className="hud-ammo">
        <div className="ammo-main"><strong>{snapshot.weapons[snapshot.selectedWeapon]?.ammo ?? 0}</strong><span>/ {snapshot.weapons[snapshot.selectedWeapon]?.reserve ?? 0}</span></div>
        <span className="ammo-name">{snapshot.weapons[snapshot.selectedWeapon]?.shortName}</span>
        <span className="ammo-hint"><kbd>R</kbd> RELOAD</span>
      </div>
      <div className="hud-controls"><span><kbd>WASD</kbd> MOVE</span><span><Mouse size={12} /> AIM / FIRE</span><span><kbd>E</kbd> INTERACT</span><span><kbd>ESC</kbd> PAUSE</span></div>
    </div>
  );
}

export default function Battleworld() {
  const hostRef = useRef<HTMLDivElement>(null);
  const gameRef = useRef<BattleworldGame | null>(null);
  const snapshotRef = useRef<GameSnapshot>(INITIAL_SNAPSHOT);
  const [snapshot, setSnapshot] = useState<GameSnapshot>(INITIAL_SNAPSHOT);
  const [controlsOpen, setControlsOpen] = useState(false);
  const [selectedMarker, setSelectedMarker] = useState<string | null>(null);
  const [lockError, setLockError] = useState(false);

  useEffect(() => {
    if (!hostRef.current) return;
    const game = new BattleworldGame(hostRef.current, {
      onSnapshot: (next) => {
        snapshotRef.current = next;
        setSnapshot(next);
      },
      onPause: () => undefined,
      onMap: () => {
        const game = gameRef.current;
        if (!game) return;
        if (snapshotRef.current.status === 'map') game.closeMap();
        else if (snapshotRef.current.status === 'playing') game.openMap();
      },
      onLockError: () => setLockError(true),
    });
    gameRef.current = game;
    const params = new URLSearchParams(window.location.search);
    if (params.get('play') === '1' || params.get('autoplay') === '1') game.start();
    return () => {
      game.dispose();
      gameRef.current = null;
    };
  }, []);

  const start = () => {
    setLockError(false);
    gameRef.current?.start();
  };
  const openControls = () => {
    if (snapshotRef.current.status === 'playing') gameRef.current?.pause();
    setControlsOpen(true);
  };

  const selected = MAP_MARKERS.find((marker) => marker.id === selectedMarker) ?? null;
  const activeStatus = snapshot.status;
  const minutes = Math.floor(snapshot.gameTime / 60);
  const seconds = Math.floor(snapshot.gameTime % 60).toString().padStart(2, '0');

  return (
    <main className={`battleworld-shell status-${activeStatus}`}>
      <div ref={hostRef} className="battleworld-host" />
      {activeStatus === 'ready' && (
        <section className="launch-screen">
          <div className="launch-top"><div className="launch-brand"><DoomSigil small /><span>BATTLEWORLD</span></div><span>REWYND ORIGINALS · CHAPTER 2</span></div>
          <div className="launch-content">
            <div className="launch-copy">
              <span className="launch-eyebrow"><i /> WORLD EVENT · GOD EMPEROR DOOM</span>
              <h1>BATTLE<span>WORLD</span></h1>
              <h2>ONE WORLD. ONE EMPEROR.</h2>
              <p>The Avengers fell. The multiverse shattered. One island rose from the ruins — and its ruler is waiting.</p>
              <div className="launch-features"><span><Users size={16} /> SOLO BATTLE ROYALE</span><span><Crown size={16} /> 3 BOSS ENCOUNTERS</span><span><PackageOpen size={16} /> LOOT & UPGRADES</span></div>
              <button type="button" className="launch-play" onClick={start}><span>DROP INTO BATTLEWORLD</span><Play size={22} fill="currentColor" /></button>
              <p className="launch-note">Keyboard & mouse recommended · Click to capture mouse · <kbd>ESC</kbd> to pause</p>
            </div>
            <div className="launch-event-card">
              <span className="event-tag">LIVE EVENT</span>
              <DoomSigil />
              <div><span>FINAL BOSS</span><strong>GOD EMPEROR<br />DOOM</strong><p>Three attack phases. One throne.</p></div>
              <div className="event-detail"><span><Gem size={14} /> MYTHIC REWARD</span><span>DOOMSTADT</span></div>
            </div>
          </div>
          <div className="launch-bottom"><span>CHAPTER 2 · SEASON: DOOMSDAY</span><span>03 / 03 BOSSES</span><span>BUILD 2.0.26</span></div>
        </section>
      )}

      {activeStatus !== 'ready' && <HUD snapshot={snapshot} onControls={openControls} />}
      <BossBars snapshot={snapshot} />
      {snapshot.notificationId > 0 && activeStatus === 'playing' && <Notification snapshot={snapshot} />}

      {activeStatus === 'paused' && (
        <div className="game-modal-overlay"><div className="pause-panel game-modal">
          <span className="modal-eyebrow">CHAPTER 2 · DOOMSDAY</span>
          <h2>PAUSED</h2>
          <p>The battle for Battleworld is waiting.</p>
          <div className="pause-stats"><span><Trophy size={18} /> {snapshot.eliminations}<small>ELIMINATIONS</small></span><span><Crown size={18} /> {snapshot.bossDefeated}<small>BOSSES DEFEATED</small></span><span><PackageOpen size={18} /> {snapshot.openedCaches}<small>CACHES OPENED</small></span></div>
          <button type="button" className="modal-primary" onClick={() => gameRef.current?.resume()}><Play size={18} fill="currentColor" /> RESUME</button>
          <button type="button" className="modal-secondary" onClick={() => setControlsOpen(true)}><Keyboard size={18} /> CONTROLS</button>
          <button type="button" className="modal-secondary" onClick={start}><RotateCcw size={18} /> RESTART RUN</button>
        </div></div>
      )}

      {activeStatus === 'map' && (
        <div className="map-screen">
          <div className="map-topbar"><div className="launch-brand"><DoomSigil small /><span>BATTLEWORLD</span></div><span>DOOMSDAY · WORLD MAP</span><button type="button" onClick={() => gameRef.current?.closeMap()}><kbd>M</kbd> CLOSE <X size={18} /></button></div>
          <div className="map-main">
            <div className="map-canvas"><IslandMap snapshot={snapshot} detailed onMarker={setSelectedMarker} /><div className="map-ocean-label">THE MULTIVERSE SEA</div></div>
            <aside className="map-sidebar">
              <span className="modal-eyebrow">TACTICAL OVERVIEW</span><h2>{selected ? selected.label : 'BATTLEWORLD'}</h2><p>{selected ? selected.subtitle : 'An island forged from the remnants of every reality.'}</p>
              {selected && <div className="map-selected-details"><span>POI TYPE <strong>{selected.kind.toUpperCase()}</strong></span><span>STATUS <strong>{snapshot.defeatedIds.includes(selected.id) ? 'DEFEATED' : 'ACTIVE'}</strong></span></div>}
              <div className="map-mission"><Crown size={19} /><div><span>WORLD EVENT</span><strong>THE REIGN OF DOOM</strong><p>Defeat the God Emperor at Doomstadt Citadel.</p></div></div>
              <div className="map-legend"><span><i className="legend-player" /> Your position</span><span><i className="legend-boss" /> Boss encounter</span><span><i className="legend-loot" /> Loot & supplies</span><span><i className="legend-city" /> Points of interest</span></div>
              <button type="button" className="modal-primary" onClick={() => gameRef.current?.closeMap()}><MapIcon size={17} /> RETURN TO ISLAND</button>
              <div className="map-bottom-hint">Click a POI to inspect · <kbd>M</kbd> to return</div>
            </aside>
          </div>
        </div>
      )}

      {(activeStatus === 'dead' || activeStatus === 'victory') && (
        <div className="game-modal-overlay"><div className={`result-panel game-modal ${activeStatus}`}>
          <DoomSigil small />
          <span className="modal-eyebrow">{activeStatus === 'victory' ? 'WORLD EVENT COMPLETE' : 'BATTLEWORLD ELIMINATION'}</span>
          <h2>{activeStatus === 'victory' ? 'DOOM HAS FALLEN' : 'YOU WERE ELIMINATED'}</h2>
          <p>{activeStatus === 'victory' ? 'The throne is empty. The island is free. Your legend begins.' : 'The God Emperor still rules. Regroup and challenge him again.'}</p>
          <div className="result-stats"><span><strong>{snapshot.eliminations}</strong> ELIMINATIONS</span><span><strong>{snapshot.bossDefeated}</strong> BOSSES</span><span><strong>{minutes}:{seconds}</strong> SURVIVED</span></div>
          <button type="button" className="modal-primary" onClick={start}><RotateCcw size={18} /> PLAY AGAIN</button>
        </div></div>
      )}

      {controlsOpen && (
        <div className="controls-overlay"><div className="controls-card">
          <button type="button" className="controls-close" onClick={() => setControlsOpen(false)} aria-label="Close controls"><X size={22} /></button>
          <span className="modal-eyebrow">FIELD MANUAL</span><h2>CONTROLS</h2>
          <div className="controls-grid"><div><kbd>WASD</kbd><span>Move</span></div><div><Mouse size={19} /><span>Aim / fire</span></div><div><kbd>SHIFT</kbd><span>Sprint</span></div><div><kbd>SPACE</kbd><span>Jump</span></div><div><kbd>1 2 3</kbd><span>Switch weapon</span></div><div><kbd>R</kbd><span>Reload</span></div><div><kbd>E</kbd><span>Interact / loot</span></div><div><kbd>M</kbd><span>World map</span></div></div>
          <div className="controls-tip"><PackageOpen size={18} /><p>Open caches to restock ammo, shields and health. Defeat the two heralds for weapon upgrades, then challenge God Emperor Doom.</p></div>
          <button type="button" className="modal-primary" onClick={() => setControlsOpen(false)}>GOT IT</button>
        </div></div>
      )}
      {lockError && <div className="lock-error">Mouse capture was blocked. Click the game to try again.</div>}
      <div className="cinematic-grain" aria-hidden="true" />
    </main>
  );
}

function Notification({ snapshot }: { snapshot: GameSnapshot }) {
  const [visible, setVisible] = useState(false);
  useEffect(() => {
    setVisible(true);
    const timer = window.setTimeout(() => setVisible(false), 3600);
    return () => window.clearTimeout(timer);
  }, [snapshot.notificationId]);
  if (!visible) return null;
  return <div className="game-notification"><Crosshair size={17} /><span>{snapshot.notification}</span></div>;
}
