import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ArrowRight, Check, Copy, Crosshair, Focus, Hammer, Heart, LogOut, Pause, Play, RotateCcw, Shield, Skull, TreePine, Trophy, Users, Volume2, VolumeX, Wind,
} from 'lucide-react';
import { ERAS, type Era } from '../data/eras';
import { BOT_TIERS } from '../game/bots';
import { RewyndGame } from '../game/engine';
import { ArenaNetwork, inviteUrl, makePlayerId, roomFromLocation, type PeerInfo, type RoomInfo } from '../game/network';
import type { HudState, MatchResult, WeaponView } from '../game/types';
import { loadProfile, rankFor, recordMatch, type Profile } from '../lib/profile';

interface Props {
  era: Era;
  focusOpen: boolean;
  setFocusOpen: (open: boolean) => void;
  onExit: () => void;
  onChangeEra: (id: number) => void;
  soundOn: boolean;
  onToggleMute: () => void;
}

interface FinishedResult extends MatchResult {
  earned: number;
  profile: Profile;
}

const CONFETTI_COLORS = ['#d7ff45', '#ff6b45', '#7ce8ff', '#ffd166', '#ffffff'];

function formatClock(seconds: number) {
  const s = Math.max(0, Math.floor(seconds));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
}

function WeaponGlyph({ kind }: { kind: WeaponView['kind'] }) {
  if (kind === 'shotgun') {
    return (
      <svg viewBox="0 0 64 24" aria-hidden="true">
        <path d="M3 9h37v5H3zM40 10l15-3 5 2v5l-7 1-13-2zM9 14h9v7h-5v-5H9z" fill="currentColor" />
      </svg>
    );
  }
  if (kind === 'sniper') {
    return (
      <svg viewBox="0 0 64 24" aria-hidden="true">
        <path d="M2 11h49v3H2zM51 9h11v7H51zM14 7h14v3H14zM25 14h6v8h-4v-5h-2z" fill="currentColor" />
      </svg>
    );
  }
  return (
    <svg viewBox="0 0 64 24" aria-hidden="true">
      <path d="M4 9h37v6H4zM41 10l16-3 5 2v5l-8 2-13-1zM10 15h8v7h-5v-4h-3zM22 6h15v3H22z" fill="currentColor" />
    </svg>
  );
}

export default function GameShell({ era, focusOpen, setFocusOpen, onExit, onChangeEra, soundOn, onToggleMute }: Props) {
  const hostRef = useRef<HTMLDivElement>(null);
  const miniRef = useRef<HTMLCanvasElement>(null);
  const crossRef = useRef<HTMLDivElement>(null);
  const engineRef = useRef<RewyndGame | null>(null);
  const netRef = useRef<ArenaNetwork | null>(null);
  const resultRef = useRef<FinishedResult | null>(null);
  const pausedRef = useRef(false);
  const resumeAfterFocusRef = useRef(false);
  const pausedByVisibilityRef = useRef(false);
  const toastTimerRef = useRef<number | undefined>(undefined);
  const [runId, setRunId] = useState(0);
  const [hud, setHud] = useState<HudState | null>(null);
  const [result, setResult] = useState<FinishedResult | null>(null);
  const [paused, setPaused] = useState(false);
  const [toast, setToast] = useState<{ id: number; text: string } | null>(null);
  const [peers, setPeers] = useState<PeerInfo[]>([]);
  const [copied, setCopied] = useState(false);
  const [roomInfo, setRoomInfo] = useState<RoomInfo>(() => ({
    code: roomFromLocation(era.id), online: 1, connected: false, isHost: true, configured: true,
  }));
  const soundRef = useRef(soundOn);
  soundRef.current = soundOn;
  resultRef.current = result;
  pausedRef.current = paused;

  const nextEra = useMemo(() => ERAS[(era.id + 1) % ERAS.length], [era.id]);

  /* Create a fresh game instance for every drop / rematch. */
  useEffect(() => {
    const host = hostRef.current;
    if (!host) return;
    let cancelled = false;
    let game: RewyndGame | null = null;
    let net: ArenaNetwork | null = null;
    setHud(null);
    setResult(null);
    setPaused(false);
    setPeers([]);
    setCopied(false);
    resumeAfterFocusRef.current = false;
    const roomCode = roomFromLocation(era.id);
    setRoomInfo({ code: roomCode, online: 1, connected: false, isHost: true, configured: true });

    const profile = loadProfile();
    const playerId = makePlayerId();

    RewyndGame.create(host, era, {
      muted: !soundRef.current,
      onState: (state) => setHud(state),
      onEnd: (match) => {
        const { profile: nextProfile, earned } = recordMatch(match);
        const finished: FinishedResult = { ...match, earned, profile: nextProfile };
        resultRef.current = finished;
        setResult(finished);
        setPaused(false);
      },
      onToast: (text) => {
        setToast({ id: Date.now(), text });
        window.clearTimeout(toastTimerRef.current);
        toastTimerRef.current = window.setTimeout(() => setToast(null), 2300);
      },
      onHumanShot: (targetId, damage) => net?.sendHumanDamage(targetId, damage),
      onBotShot: (botId, damage) => net?.sendBotDamage(botId, damage),
      onBotDamageHuman: (targetId, damage, botName) => net?.sendBotDamageHuman(targetId, damage, botName),
      onBotKilled: (info) => net?.broadcastBotKill(info),
      onLocalDeath: (killer) => net?.broadcastLocalDeath(killer),
    }).then((created) => {
      if (cancelled) {
        created.dispose();
        return;
      }
      game = created;
      engineRef.current = created;
      created.setLocalIdentity(playerId, profile.callsign || 'Player');
      if (import.meta.env.DEV) (window as unknown as Record<string, unknown>).__rewyndGame = created;
      created.start();
      net = new ArenaNetwork(created, roomCode, { id: playerId, name: profile.callsign || 'Player' }, {
        onPeers: (nextPeers, info) => {
          if (cancelled) return;
          setPeers(nextPeers);
          setRoomInfo(info);
        },
        onStatus: (info) => {
          if (!cancelled) setRoomInfo(info);
        },
        onError: (message) => {
          if (cancelled) return;
          setToast({ id: Date.now(), text: message });
          window.clearTimeout(toastTimerRef.current);
          toastTimerRef.current = window.setTimeout(() => setToast(null), 2800);
        },
      });
      netRef.current = net;
      net.start();
      document.title = `Rewynd · Live Session — ${era.label}`;
    }).catch((error) => {
      console.error('[Rewynd] failed to start game', error);
      if (!cancelled) {
        setToast({ id: Date.now(), text: 'The arena could not start. Try reloading.' });
      }
    });

    return () => {
      cancelled = true;
      window.clearTimeout(toastTimerRef.current);
      document.title = 'Rewynd — Interactive Archive';
      net?.disconnect();
      netRef.current = null;
      game?.dispose();
      engineRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [runId, era.id]);

  /* Keep engine mute state in sync with the profile-backed switch. */
  useEffect(() => {
    engineRef.current?.setMuted(!soundOn);
  }, [soundOn]);

  /* Focus Mode pauses and resumes the match. */
  useEffect(() => {
    const game = engineRef.current;
    if (!game) return;
    if (focusOpen) {
      if (!game.isPaused() && !resultRef.current) {
        game.setPaused(true);
        pausedRef.current = true;
        setPaused(true);
        if (!pausedByVisibilityRef.current) resumeAfterFocusRef.current = true;
      }
    } else if (resumeAfterFocusRef.current) {
      resumeAfterFocusRef.current = false;
      if (!resultRef.current && game.isPaused()) {
        game.setPaused(false);
        pausedRef.current = false;
        setPaused(false);
      }
    }
  }, [focusOpen]);

  /* Pause on tab switch, then greet returning players with the study note. */
  useEffect(() => {
    const onVisibility = () => {
      const game = engineRef.current;
      if (!game) return;
      if (document.hidden) {
        if (!resultRef.current && !game.isPaused()) {
          game.setPaused(true);
          pausedRef.current = true;
          setPaused(true);
          pausedByVisibilityRef.current = true;
        }
      } else if (pausedByVisibilityRef.current) {
        pausedByVisibilityRef.current = false;
        const camo = loadProfile().camoOnBlur;
        if (camo && !resultRef.current) {
          resumeAfterFocusRef.current = true;
          setFocusOpen(true);
        } else if (!resultRef.current && game.isPaused()) {
          game.setPaused(false);
          pausedRef.current = false;
          setPaused(false);
        }
      }
    };
    document.addEventListener('visibilitychange', onVisibility);
    return () => document.removeEventListener('visibilitychange', onVisibility);
  }, [setFocusOpen]);

  const togglePause = useCallback(() => {
    const game = engineRef.current;
    if (!game || resultRef.current || focusOpen) return;
    if (game.isPaused()) {
      resumeAfterFocusRef.current = false;
      game.setPaused(false);
      pausedRef.current = false;
      setPaused(false);
    } else if (game.getPhase() === 'playing' || game.getPhase() === 'dropping') {
      game.setPaused(true);
      pausedRef.current = true;
      setPaused(true);
    }
  }, [focusOpen]);

  /* Keyboard shortcuts that live above the engine. */
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.code === 'Escape') {
        if (focusOpen) return;
        e.preventDefault();
        togglePause();
      } else if (e.code === 'KeyM' && !focusOpen) {
        onToggleMute();
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [focusOpen, togglePause, onToggleMute]);

  /* Smooth custom crosshair that follows the pointer. */
  useEffect(() => {
    const onMove = (e: MouseEvent) => {
      if (crossRef.current) crossRef.current.style.transform = `translate3d(${e.clientX}px, ${e.clientY}px, 0)`;
    };
    window.addEventListener('mousemove', onMove);
    return () => window.removeEventListener('mousemove', onMove);
  }, []);

  /* Paint the minimap whenever the HUD updates. */
  useEffect(() => {
    if (hud && miniRef.current) engineRef.current?.drawMinimap(miniRef.current);
  }, [hud]);

  /* Lock page scrolling while the arena is open. */
  useEffect(() => {
    const prev = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      document.body.style.overflow = prev;
    };
  }, []);

  const restart = () => {
    resumeAfterFocusRef.current = false;
    setRunId((n) => n + 1);
  };

  const copyInvite = async () => {
    const link = inviteUrl(roomInfo.code || roomFromLocation(era.id), era.id);
    try {
      await navigator.clipboard.writeText(link);
    } catch {
      window.prompt('Copy this invite link', link);
    }
    setCopied(true);
    window.setTimeout(() => setCopied(false), 2200);
  };

  const phase = hud?.phase ?? 'dropping';
  const showHud = hud && phase !== 'dropping';
  const showDropIntro = hud && phase === 'dropping' && !result;
  const activeWeapon = hud?.weapons.find((w) => w.active);
  const rank = result ? rankFor(result.profile.wins) : null;
  const eraIndex = ERAS.findIndex((e) => e.id === era.id);

  return (
    <div className="game-shell" role="dialog" aria-modal="true" aria-label={`${era.name} — browser arena`}>
      <div ref={hostRef} className="game-canvas-host" />

      {!hud && (
        <div className="game-loading">
          <div className="game-loading-mark">R</div>
          <span>Preparing your drop…</span>
        </div>
      )}

      {showDropIntro && (
        <div className="drop-overlay">
          <div className="drop-watermark" aria-hidden="true">{era.code}</div>
          <div className="drop-copy">
            <span className="drop-kicker"><span className="live-dot" /> Now entering · {era.label}</span>
            <h2>{era.name}</h2>
            <p>{era.mapName} · {era.bots} players · 1 winner</p>
            <div className="drop-tech">
              <span className="drop-tech-chip">{hud?.backend ?? 'WebGL2'} renderer</span>
              <span className="drop-tech-chip">5 bot levels</span>
              <span className="drop-tech-chip">{roomInfo.online > 1 ? `${roomInfo.online} players in room` : `Room ${roomInfo.code.toUpperCase()}`}</span>
            </div>
          </div>
          <div className="drop-meter-wrap">
            <div className="drop-meter"><span style={{ width: `${Math.round((hud?.dropProgress ?? 0) * 100)}%` }} /></div>
            <span>Skydive in progress</span>
          </div>
        </div>
      )}

      {showHud && !result && (
        <>
          <div className={`hud ${paused ? 'is-paused' : ''}`}>
            <div className={`storm-vignette ${hud.stormOutside ? 'on' : ''}`} />
            <div key={hud.hurtSeq} className={`hurt-flash ${hud.hurtSeq > 0 ? 'go' : ''}`} />

            <div className="hud-left">
              <div className="hud-brand">
                <span className="hud-brand-mark">R</span>
                <div>
                  <strong>REWYND</strong>
                  <span>{era.label} · {era.name}</span>
                </div>
              </div>
              <div className="hud-net">
                <span className={roomInfo.connected ? 'ok' : ''}>
                  <i /> {roomInfo.online > 1 || roomInfo.connected ? `${roomInfo.online} in ${roomInfo.code.toUpperCase()}` : 'Solo arena'}
                </span>
                <em>{hud.backend} · {hud.fps} fps</em>
              </div>
              <div className="hud-stats">
                <div className="hud-stat">
                  <span>Alive</span>
                  <strong>{hud.alive}<small>/{hud.total}</small></strong>
                </div>
                <div className="hud-stat">
                  <span>Elims</span>
                  <strong>{String(hud.kills).padStart(2, '0')}</strong>
                </div>
              </div>
              <button type="button" className="hud-menu-btn" onClick={togglePause}>
                <Pause size={14} /> Menu <kbd>Esc</kbd>
              </button>
            </div>

            <div className="hud-center">
              <div className={`hud-storm ${hud.stormOutside ? 'danger' : ''}`}>
                <Wind size={15} />
                <span>{hud.stormLabel}</span>
                <strong>{hud.stormLabel === 'Final storm' ? 'FINAL' : formatClock(hud.stormTime)}</strong>
                <i>Phase {hud.stormPhase}/6</i>
              </div>
              <div className="hud-feed">
                {hud.feed.slice(-4).map((item) => (
                  <div key={item.id} className={`feed-row ${item.tone}`}>{item.text}</div>
                ))}
              </div>
            </div>

            <div className="hud-right">
              <div className="minimap-card">
                <canvas ref={miniRef} width={384} height={384} aria-label="Minimap" />
                <div className="minimap-top">
                  <span><i className="dot storm-dot" /> Storm</span>
                  <span><i className="dot chest-dot" /> Chest</span>
                  <span><i className="dot rival-dot" /> Rival</span>
                </div>
              </div>
            </div>

            <div className="hud-vitals">
              <div className="vital-row shield">
                <Shield size={17} />
                <div className="vital-bar"><span style={{ width: `${Math.min(100, (hud.shield / hud.maxShield) * 100)}%` }} /></div>
                <strong>{hud.shield}<small>/{hud.maxShield}</small></strong>
              </div>
              <div className="vital-row health">
                <Heart size={17} />
                <div className="vital-bar"><span style={{ width: `${hud.health}%` }} /></div>
                <strong>{hud.health}</strong>
              </div>
              <div className="vitals-meta">
                <span><Hammer size={13} /> Wood <strong>{hud.wood}</strong></span>
                <span>Q · Wall <em>30</em></span>
                <span><TreePine size={13} /> F · Harvest</span>
              </div>
            </div>

            <div className="hud-bottom">
              {hud.prompt && !paused && (
                <div className="interact-prompt">
                  <kbd>{hud.prompt.key}</kbd> {hud.prompt.label}
                </div>
              )}
              <div className="weapon-belt">
                {hud.weapons.map((w) => (
                  <div key={w.slot} className={`weapon-slot ${w.active ? 'active' : ''}`} style={{ ['--rarity' as string]: w.rarityColor }}>
                    <div className="weapon-top">
                      <span className="weapon-slot-num">{w.slot}</span>
                      <span className="weapon-glyph"><WeaponGlyph kind={w.kind} /></span>
                      <span className="weapon-rarity">{w.rarity}</span>
                    </div>
                    <div className="weapon-name">{w.name}</div>
                    <div className="weapon-ammo">
                      <strong className={w.mag === 0 ? 'empty' : ''}>{w.mag}</strong>
                      <span>/ {w.reserve}</span>
                      {w.active && hud.reloading > 0 && (
                        <em>{Math.max(0, hud.reloadTotal - hud.reloading).toFixed(1)}s</em>
                      )}
                    </div>
                    {w.active && hud.reloading > 0 && (
                      <div className="reload-track">
                        <span style={{ width: `${Math.min(100, Math.max(0, (1 - hud.reloading / Math.max(0.01, hud.reloadTotal)) * 100))}%` }} />
                      </div>
                    )}
                    {w.active && hud.reloading <= 0 && <i className="weapon-active-line" />}
                  </div>
                ))}
              </div>
            </div>

            <div className="hud-bottom-right">
              <button type="button" className="hud-icon-btn" onClick={onToggleMute} aria-label={soundOn ? 'Mute sound' : 'Unmute sound'}>
                {soundOn ? <Volume2 size={16} /> : <VolumeX size={16} />}
              </button>
              <button type="button" className="hud-focus-btn" onClick={() => setFocusOpen(true)}>
                <Focus size={14} /> Focus <kbd>~</kbd>
              </button>
            </div>

            {phase === 'playing' && hud.matchTime < 15 && !paused && (
              <div className="controls-hint">
                <span><kbd>WASD</kbd> Move</span>
                <span><kbd>Shift</kbd> Sprint</span>
                <span><kbd>Space</kbd> Jump</span>
                <span><kbd>Click</kbd> Shoot</span>
                <span><kbd>E</kbd> Loot</span>
                <span><kbd>F</kbd> Harvest</span>
                <span><kbd>Q</kbd> Build</span>
                <span><kbd>1–3</kbd> Weapons</span>
              </div>
            )}

            {toast && <div key={toast.id} className="game-toast">{toast.text}</div>}

            {hud.popups.map((p) => (
              <div key={p.id} className={`damage-popup ${p.kind}`} style={{ left: `${p.x}%`, top: `${p.y}%` }}>
                {p.kind === 'kill' ? 'ELIMINATED' : `-${p.amount}`}
              </div>
            ))}
          </div>

          {!paused && (
            <div ref={crossRef} className="crosshair" aria-hidden="true">
              <span className="ch-line top" />
              <span className="ch-line bottom" />
              <span className="ch-line left" />
              <span className="ch-line right" />
              <span className="ch-dot" />
              {hud.hitSeq > 0 && <span key={hud.hitSeq} className="hitmarker" />}
            </div>
          )}
        </>
      )}

      {paused && !result && !focusOpen && (
        <div className="pause-overlay">
          <div className="pause-card">
            <div className="pause-head">
              <span className="eyebrow"><span className="live-dot" /> Match paused</span>
              <h2>Take a breather.</h2>
              <p>{era.label} · {era.name} — the storm waits for you.</p>
            </div>
            <div className="pause-actions">
              <button type="button" className="btn btn-lime" onClick={togglePause}><Play size={17} /> Resume drop</button>
              <button type="button" className="btn btn-ghost-dark" onClick={() => setFocusOpen(true)}><Focus size={17} /> Focus Mode <kbd>~</kbd></button>
              <button type="button" className="btn btn-ghost-dark" onClick={restart}><RotateCcw size={16} /> Restart drop</button>
              <button type="button" className="btn btn-ghost-dark" onClick={onExit}><LogOut size={16} /> Exit to archive</button>
            </div>
            <div className="pause-controls">
              <div><kbd>W A S D</kbd><span>Move</span></div>
              <div><kbd>Shift</kbd><span>Sprint</span></div>
              <div><kbd>Space</kbd><span>Jump / double jump</span></div>
              <div><kbd>Click</kbd><span>Shoot</span></div>
              <div><kbd>R</kbd><span>Reload</span></div>
              <div><kbd>1 2 3</kbd><span>Switch weapon</span></div>
              <div><kbd>E</kbd><span>Open chest</span></div>
              <div><kbd>F</kbd><span>Harvest tree</span></div>
              <div><kbd>Q</kbd><span>Build wall (30 wood)</span></div>
              <div><kbd>M</kbd><span>Mute / unmute</span></div>
              <div><kbd>~</kbd><span>Focus Mode</span></div>
              <div><kbd>Esc</kbd><span>Pause / resume</span></div>
            </div>
            <div className="pause-perk">
              <span>Era perk</span>
              <strong>{era.perk.name}</strong>
              <p>{era.perk.desc}</p>
            </div>
            <div className="pause-net">
              <div className="pause-net-head">
                <span><Users size={15} /> Arena room <strong>{roomInfo.code.toUpperCase()}</strong></span>
                <button type="button" className="btn btn-ghost-dark btn-small" onClick={() => void copyInvite()}>
                  {copied ? <Check size={14} /> : <Copy size={14} />} {copied ? 'Invite copied' : 'Copy invite link'}
                </button>
              </div>
              <div className="pause-peers">
                {peers.map((peer) => (
                  <div key={peer.id} className={`pause-peer ${peer.isSelf ? 'self' : ''} ${peer.alive ? '' : 'down'}`}>
                    <span className="peer-dot" />
                    <span className="peer-name">{peer.name}{peer.isSelf ? ' (you)' : ''}{peer.isHost ? ' · host' : ''}</span>
                    <strong>{peer.kills} elims</strong>
                  </div>
                ))}
              </div>
              <p className="pause-net-hint">
                Open the invite link to join the same era. Shared bots, one storm and live PvP — the first player hosts and the room keeps going if they leave.
              </p>
              <div className="pause-tiers">
                <span>Bot levels</span>
                <div>
                  {BOT_TIERS.map((tier) => (
                    <i key={tier.key} style={{ ['--tier-color' as string]: tier.color }}>{tier.name}</i>
                  ))}
                </div>
              </div>
            </div>
          </div>
        </div>
      )}

      {result && (
        <div className={`result-overlay ${result.won ? 'won' : 'lost'}`}>
          {result.won && (
            <div className="confetti" aria-hidden="true">
              {Array.from({ length: 34 }).map((_, i) => (
                <span
                  key={i}
                  style={{
                    left: `${(i * 37 + 7) % 100}%`,
                    background: CONFETTI_COLORS[i % CONFETTI_COLORS.length],
                    animationDelay: `${(i % 11) * 0.13}s`,
                    animationDuration: `${2.4 + (i % 5) * 0.32}s`,
                  }}
                />
              ))}
            </div>
          )}
          <div className="result-card">
            <div className="result-topline">
              <span><span className="live-dot" /> {era.label} · {era.mapName}</span>
              <span>{result.won ? 'Last one standing' : 'Run complete'}</span>
            </div>
            <div className="result-headline">
              {result.won ? <Trophy size={44} /> : <Skull size={44} />}
              <div>
                <span className="result-kicker">{result.won ? 'Era conquered' : 'Better luck next drop'}</span>
                <h2>{result.won ? 'VICTORY' : 'ELIMINATED'}</h2>
              </div>
            </div>
            <div className="result-main">
              <div className="result-place">
                <span>Placement</span>
                <strong>#{result.placement}<small> / {era.bots + Math.max(0, peers.length - 1)}</small></strong>
              </div>
              <div className="result-stats">
                <div><span>Eliminations</span><strong>{result.kills}</strong></div>
                <div><span>Damage dealt</span><strong>{result.damage}</strong></div>
                <div><span>Points earned</span><strong>+{result.earned}</strong></div>
                <div><span>Rank</span><strong>{rankFor(result.profile.wins).title}</strong></div>
              </div>
              {result.won ? (
                <div className="result-note win">
                  <span>Drop mastered</span>
                  <p>{era.name} is yours. {result.kills >= 5 ? 'A proper demolition derby.' : 'Clean, calm and clinical.'} The next era is waiting.</p>
                </div>
              ) : (
                <div className="result-note">
                  <span>Tip from the island</span>
                  <p>{result.kills === 0 ? 'Open a chest (E) before the first fight — a better weapon changes everything.' : 'Build a wall (Q) when your shield breaks. Thirty wood buys you three seconds.'}</p>
                </div>
              )}
            </div>
            <div className="result-actions">
              <button type="button" className="btn btn-lime" onClick={restart}><RotateCcw size={17} /> Drop again</button>
              <button type="button" className="btn btn-ghost" onClick={() => onChangeEra(nextEra.id)}>
                <span>Next era · {nextEra.code} {nextEra.name}</span> <ArrowRight size={17} />
              </button>
              <button type="button" className="btn btn-ghost" onClick={onExit}><LogOut size={16} /> Exit to archive</button>
            </div>
            <div className="result-foot">
              <span><Crosshair size={13} /> Era {String(eraIndex).padStart(2, '0')} of 14</span>
              <span><Shield size={13} /> Perk: {era.perk.name}</span>
              <span><Focus size={13} /> Press <kbd>~</kbd> to look busy</span>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
