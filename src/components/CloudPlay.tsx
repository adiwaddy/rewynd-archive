import { useCallback, useEffect, useRef, useState } from 'react';
import {
  Check, Cloud, CloudOff, ExternalLink, LoaderCircle, Maximize2, RefreshCw, Server, X,
} from 'lucide-react';
import {
  allocateCloudSession,
  cancelCloudSession,
  cloudConfigured,
  fetchCloudStatus,
  getCloudSession,
  heartbeatCloudSession,
  isSafeStreamUrl,
  type CloudSession,
  type CloudStatus,
} from '../lib/cloud';
import LocalPlay from './LocalPlay';

type Phase = 'idle' | 'checking' | 'allocating' | 'waiting' | 'live' | 'offline' | 'failed';

type StreamTransport = 'webrtc' | 'websockets' | 'webtransport';

interface StreamTelemetry {
  fps: number | null;
  encoder: string | null;
  video: boolean | null;
  audio: boolean | null;
  fullColor: boolean | null;
  transport: StreamTransport | null;
  status: string | null;
  roundTripMs: number | null;
  role: string | null;
  audioCodec: string | null;
}

const EMPTY_TELEMETRY: StreamTelemetry = {
  fps: null,
  encoder: null,
  video: null,
  audio: null,
  fullColor: null,
  transport: null,
  status: null,
  roundTripMs: null,
  role: null,
  audioCodec: null,
};

function metric(value: unknown): number | null {
  if (value === null || value === undefined || value === '') return null;
  const parsed = Number(value);
  return Number.isFinite(parsed) && parsed >= 0 ? parsed : null;
}

function text(value: unknown, length = 40): string | null {
  return typeof value === 'string' && value.length > 0 ? value.slice(0, length) : null;
}

interface CloudPlayProps {
  eraId: number;
  eraName: string;
  playerName: string;
  launchRequest?: number;
}

const EMPTY_STATUS: CloudStatus = { online: 0, freeSlots: 0, activeSessions: 0, nodes: [] };

const WAIT_STEPS = [
  { key: 'queued', label: 'Session queued' },
  { key: 'claimed', label: 'GPU node assigned' },
  { key: 'starting', label: 'Rewynd Engine starting' },
  { key: 'live', label: 'Stream live' },
] as const;

function stepIndex(status: CloudSession['status'] | undefined): number {
  if (!status) return 0;
  const idx = WAIT_STEPS.findIndex((step) => step.key === status);
  return idx < 0 ? 0 : idx;
}

export default function CloudPlay({ eraId, eraName, playerName, launchRequest = 0 }: CloudPlayProps) {
  const [status, setStatus] = useState<CloudStatus>(EMPTY_STATUS);
  const [open, setOpen] = useState(false);
  const [phase, setPhase] = useState<Phase>('idle');
  const [session, setSession] = useState<CloudSession | null>(null);
  const [message, setMessage] = useState('');
  const [streamLoaded, setStreamLoaded] = useState(false);
  const [streamLoadGeneration, setStreamLoadGeneration] = useState(0);
  const [streamNotice, setStreamNotice] = useState('');
  const [telemetry, setTelemetry] = useState<StreamTelemetry | null>(null);
  const iframeRef = useRef<HTMLIFrameElement>(null);
  const modalRef = useRef<HTMLDivElement>(null);
  const sessionRef = useRef<CloudSession | null>(null);
  const accessTokenRef = useRef('');
  const launchGenerationRef = useRef(0);
  sessionRef.current = session;

  const refreshStatus = useCallback(async () => {
    const next = await fetchCloudStatus();
    setStatus(next);
    return next;
  }, []);

  useEffect(() => {
    if (!cloudConfigured) return;
    void refreshStatus();
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') void refreshStatus();
    }, 20000);
    return () => window.clearInterval(timer);
  }, [refreshStatus]);

  /* Lock page scroll behind the cloud player. */
  useEffect(() => {
    if (!open) return;
    document.body.classList.add('no-scroll');
    return () => document.body.classList.remove('no-scroll');
  }, [open]);

  const refreshSession = useCallback(async (id: string, accessToken: string) => {
    const next = await getCloudSession(id, accessToken);
    if (!next || accessTokenRef.current !== accessToken || sessionRef.current?.id !== id) return;
    setSession(next);
    if (next.status === 'live') {
      if (isSafeStreamUrl(next.stream_url)) {
        setPhase('live');
      } else {
        // Do not keep a billable live reservation or its heartbeat alive when
        // the runner hands back an address Chrome must refuse to load.
        void cancelCloudSession(next.id, accessToken);
        accessTokenRef.current = '';
        setPhase('failed');
        setMessage('The cloud runner returned an invalid stream address. Please try again.');
      }
    } else if (next.status === 'failed') {
      setPhase('failed');
      setMessage(next.error || 'The cloud runner could not start Rewynd Engine. Please try again.');
    } else if (next.status === 'ended') {
      setPhase('failed');
      setMessage(next.error || 'The cloud session ended.');
    }
  }, []);

  /* Poll the session while the player waits or plays. */
  useEffect(() => {
    if (!open || !session?.id || phase === 'failed') return;
    if (session.status === 'ended' || session.status === 'failed') return;
    const id = session.id;
    const accessToken = accessTokenRef.current;
    if (!accessToken) return;
    void refreshSession(id, accessToken);
    const timer = window.setInterval(() => {
      void refreshSession(id, accessToken);
    }, 1500);
    return () => window.clearInterval(timer);
  }, [open, session?.id, session?.status, phase, refreshSession]);

  /* A live process is not enough: prove that the browser is still present. */
  useEffect(() => {
    if (!open || !session?.id || phase === 'failed') return;
    if (!['queued', 'claimed', 'starting', 'live'].includes(session.status)) return;
    const id = session.id;
    const accessToken = accessTokenRef.current;
    if (!accessToken) return;
    const beat = async () => {
      const ok = await heartbeatCloudSession(id, accessToken);
      if (!ok && accessTokenRef.current === accessToken) void refreshSession(id, accessToken);
    };
    void beat();
    const timer = window.setInterval(beat, 10000);
    return () => window.clearInterval(timer);
  }, [open, session?.id, session?.status, phase, refreshSession]);

  const closeModal = useCallback(() => {
    launchGenerationRef.current += 1;
    const current = sessionRef.current;
    const accessToken = accessTokenRef.current;
    if (current && accessToken && ['queued', 'claimed', 'starting', 'live'].includes(current.status)) {
      void cancelCloudSession(current.id, accessToken);
    }
    accessTokenRef.current = '';
    if (document.fullscreenElement === modalRef.current) void document.exitFullscreen().catch(() => {});
    setOpen(false);
    setPhase('idle');
    setSession(null);
    setMessage('');
    setStreamLoaded(false);
    setStreamLoadGeneration(0);
    setStreamNotice('');
    setTelemetry(null);
  }, []);

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.code === 'Escape') {
        event.preventDefault();
        closeModal();
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, closeModal]);

  useEffect(() => {
    if (!open) return;
    const previous = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const modal = modalRef.current;
    if (!modal) return;
    (modal.querySelector<HTMLElement>('.cloud-close') ?? modal).focus();
    const onTab = (event: KeyboardEvent) => {
      if (event.key !== 'Tab') return;
      const items = [...modal.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], iframe, summary, [tabindex]:not([tabindex="-1"])')]
        .filter((element) => element.getClientRects().length > 0);
      if (!items.length) {
        event.preventDefault();
        modal.focus();
        return;
      }
      const first = items[0];
      const last = items[items.length - 1];
      if (event.shiftKey && (document.activeElement === first || document.activeElement === modal)) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    };
    modal.addEventListener('keydown', onTab);
    return () => {
      modal.removeEventListener('keydown', onTab);
      if (previous?.isConnected) previous.focus({ preventScroll: true });
    };
  }, [open]);

  const launchCloud = useCallback(async () => {
    const generation = launchGenerationRef.current + 1;
    launchGenerationRef.current = generation;
    setOpen(true);
    setMessage('');
    setPhase('checking');
    const previous = sessionRef.current;
    const previousToken = accessTokenRef.current;
    accessTokenRef.current = '';
    setSession(null);
    setStreamLoaded(false);
    setStreamLoadGeneration(0);
    setStreamNotice('');
    setTelemetry(null);
    if (previous && previousToken && ['queued', 'claimed', 'starting', 'live'].includes(previous.status)) {
      await cancelCloudSession(previous.id, previousToken);
      if (generation !== launchGenerationRef.current) return;
    }
    const latest = await refreshStatus();
    if (generation !== launchGenerationRef.current) return;
    if (latest.freeSlots <= 0) {
      setPhase('offline');
      return;
    }
    setPhase('allocating');
    const result = await allocateCloudSession(eraId, playerName);
    if (generation !== launchGenerationRef.current) {
      // Closing the modal invalidates this launch, but the server may already
      // have committed its reservation. Clean up that late response instead
      // of leaving a session with no browser owner until the heartbeat TTL.
      if (result.ok && result.session && result.access_token && ['queued', 'claimed', 'starting', 'live'].includes(result.session.status)) {
        await cancelCloudSession(result.session.id, result.access_token);
      }
      return;
    }
    if (!result.ok || !result.session || !result.access_token) {
      setPhase('offline');
      setMessage(
        result.reason === 'busy'
          ? 'Every cloud runner is busy right now.'
          : result.reason === 'not-configured'
            ? 'Cloud play is not configured on this build.'
            : result.reason === 'authentication_required'
              ? 'Cloud sign-in could not start. Ask the host to enable authenticated cloud sessions, then retry.'
              : result.reason === 'quota_exhausted'
                ? 'Your daily cloud time is used up. It resets at midnight UTC.'
                : result.reason === 'another_session_active'
                  ? 'Another cloud session is already active for this account.'
                  : result.ok && !result.access_token
                    ? 'The cloud service needs its session-security migration. Please ask the host to update it.'
                    : 'The session service could not allocate a cloud session. Check the connection and try again.',
      );
      return;
    }
    accessTokenRef.current = result.access_token;
    setSession(result.session);
    setPhase('waiting');
  }, [eraId, playerName, refreshStatus]);

  const retry = useCallback(() => {
    void launchCloud();
  }, [launchCloud]);

  const live = phase === 'live' && isSafeStreamUrl(session?.stream_url);
  const currentStep = stepIndex(session?.status);
  const waiting = phase === 'checking' || phase === 'allocating' || phase === 'waiting';

  useEffect(() => {
    if (!live || !session?.stream_url) return;
    const streamOrigin = new URL(session.stream_url).origin;
    const streamWindow = iframeRef.current?.contentWindow;
    if (!streamWindow) return;
    const sameOrigin = window.location.origin === streamOrigin;
    let active = true;
    const updateTelemetry = (patch: Partial<StreamTelemetry>) => {
      setTelemetry((current) => active ? { ...EMPTY_TELEMETRY, ...current, ...patch } : current);
    };
    const requestStats = async () => {
      if (!active) return;
      streamWindow.postMessage({ type: 'getStats' }, streamOrigin);
      if (!sameOrigin) return;
      const collect = (streamWindow as Window & {
        selkiesCollectTransportDiagnostics?: () => Promise<Record<string, unknown>>;
      }).selkiesCollectTransportDiagnostics;
      if (typeof collect !== 'function') return;
      try {
        const data = await collect.call(streamWindow);
        if (!active) return;
        const transport = data.transport === 'webrtc' || data.transport === 'websockets' || data.transport === 'webtransport'
          ? data.transport
          : null;
        const fps = metric(data.fps);
        const roundTripMs = metric(data.rtt_ms);
        const patch: Partial<StreamTelemetry> = {
          transport,
          status: text(data.status, 32),
          fps: fps === null ? null : Math.round(fps),
          roundTripMs: roundTripMs === null ? null : Math.round(roundTripMs * 10) / 10,
        };
        const encoder = text(data.encoder);
        if (encoder) patch.encoder = encoder;
        const webrtc = data.webrtc;
        if (webrtc && typeof webrtc === 'object') {
          const audioCodec = text((webrtc as Record<string, unknown>).audio_codec, 32);
          if (audioCodec) patch.audioCodec = audioCodec;
        }
        updateTelemetry(patch);
      } catch {
        // The client can reload while switching transports; the next poll retries.
      }
    };
    const onMessage = (event: MessageEvent) => {
      if (!active || event.origin !== streamOrigin || event.source !== streamWindow) return;
      const message = event.data as {
        type?: unknown;
        data?: unknown;
        video?: unknown;
        audio?: unknown;
        role?: unknown;
        mode?: unknown;
        offer?: unknown;
        pcm?: unknown;
      } | null;
      if (!message || typeof message !== 'object') return;
      if (message.type === 'stats' && message.data && typeof message.data === 'object') {
        const data = message.data as Record<string, unknown>;
        const fps = metric(data.clientFps);
        updateTelemetry({
          fps: fps === null ? null : Math.round(fps),
          encoder: text(data.encoderName),
          video: typeof data.isVideoPipelineActive === 'boolean' ? data.isVideoPipelineActive : null,
          audio: typeof data.isAudioPipelineActive === 'boolean' ? data.isAudioPipelineActive : null,
          fullColor: typeof data.video_fullcolor === 'boolean' ? data.video_fullcolor : null,
        });
      } else if (message.type === 'pipelineStatusUpdate') {
        const patch: Partial<StreamTelemetry> = {};
        if (typeof message.video === 'boolean') patch.video = message.video;
        if (typeof message.audio === 'boolean') patch.audio = message.audio;
        if (Object.keys(patch).length > 0) updateTelemetry(patch);
      } else if (message.type === 'clientRoleUpdate') {
        const role = text(message.role, 16);
        if (role) updateTelemetry({ role });
      } else if (message.type === 'streamTransport') {
        const transport = message.mode === 'websockets' || message.mode === 'webtransport' || message.mode === 'webrtc'
          ? message.mode
          : null;
        if (transport) updateTelemetry({ transport });
      } else if (message.type === 'transportAdvice') {
        if (message.offer === 'websockets') {
          setStreamNotice('Selkies reported a WebRTC connection failure and recommends its WebSocket fallback. Use the stream’s connection panel to inspect or switch transport.');
        } else if (message.offer === null) {
          setStreamNotice('');
        }
      } else if (message.type === 'audioCodingUpdate' && typeof message.pcm === 'boolean') {
        updateTelemetry({ audioCodec: message.pcm ? 'PCM fallback' : 'Opus' });
      }
    };
    window.addEventListener('message', onMessage);
    // `stats` answers arrive on the parent. Other Selkies diagnostics are
    // posted on the client's own window, which is observable only same-origin.
    if (sameOrigin && streamLoaded) streamWindow.addEventListener('message', onMessage);
    const timer = window.setInterval(() => void requestStats(), 2000);
    void requestStats();
    return () => {
      active = false;
      window.removeEventListener('message', onMessage);
      if (sameOrigin && streamLoaded) streamWindow.removeEventListener('message', onMessage);
      window.clearInterval(timer);
    };
  }, [live, session?.id, session?.stream_url, streamLoaded, streamLoadGeneration]);

  const toggleFullscreen = useCallback(async () => {
    try {
      if (document.fullscreenElement === modalRef.current) {
        await document.exitFullscreen();
      } else {
        await modalRef.current?.requestFullscreen();
      }
    } catch {
      setStreamNotice('Chrome could not enter fullscreen here. Use “Stream tab” or the Selkies fullscreen control.');
    }
  }, []);

  return (
    <>
      <LocalPlay
        eraId={eraId}
        eraName={eraName}
        launchRequest={launchRequest}
        onCloudFallback={launchCloud}
      />

      {open && (
        <div className="cloud-overlay" role="dialog" aria-modal="true" aria-label="Rewynd Cloud play">
          <div ref={modalRef} className={`cloud-modal ${live ? 'is-live' : ''}`} tabIndex={-1}>
            <div className="cloud-modal-bar">
              <span className="cloud-modal-brand">
                <span className="cloud-modal-icon"><Cloud size={15} /></span>
                REWYND CLOUD <em>LIVE ENGINE SESSION</em>
              </span>
              <span className="cloud-modal-meta">{eraName} · {playerName}</span>
              <button type="button" className="cloud-close" onClick={closeModal} aria-label="Close cloud play">
                <X size={18} />
              </button>
            </div>

            {live ? (
              <div className="cloud-stream">
                <iframe
                  ref={iframeRef}
                  key={session?.id}
                  src={session!.stream_url!}
                  title={`Rewynd Cloud stream — ${eraName}`}
                  allow="fullscreen; autoplay; gamepad; clipboard-write; encrypted-media"
                  allowFullScreen
                  onLoad={() => {
                    setStreamLoaded(true);
                    setStreamLoadGeneration((generation) => generation + 1);
                  }}
                  onError={() => {
                    setPhase('failed');
                    setMessage('The Selkies stream client could not load. Check HTTPS and TCP 443, then retry.');
                  }}
                />
              </div>
            ) : (
              <div className="cloud-body">
                {waiting && (
                  <>
                    <div className="cloud-spinner"><LoaderCircle size={32} /></div>
                    <h3>{phase === 'checking' ? 'Finding a cloud runner…' : phase === 'allocating' ? 'Reserving your node…' : 'Warming up Rewynd Engine…'}</h3>
                    <p className="cloud-sub">
                      {phase === 'waiting' && session?.node_name
                        ? `Your session is on ${session.node_name}${session.node_region ? ` (${session.node_region})` : ''}. This usually takes a few seconds.`
                        : 'Supabase is brokering a GPU node for you. Keep this tab open.'}
                    </p>
                    <ol className="cloud-steps">
                      {WAIT_STEPS.map((step, index) => (
                        <li key={step.key} className={index < currentStep ? 'done' : index === currentStep ? 'active' : ''}>
                          <span>{index < currentStep ? <Check size={13} /> : index + 1}</span>
                          {step.label}
                        </li>
                      ))}
                    </ol>
                    <div className="cloud-actions">
                      <button type="button" className="btn btn-outline btn-lg" onClick={closeModal}>
                        Cancel
                      </button>
                    </div>
                    {session && <span className="cloud-session-id">Session {session.id.slice(0, 8)}</span>}
                  </>
                )}

                {(phase === 'offline' || phase === 'failed') && (
                  <>
                    <div className="cloud-offline-icon"><CloudOff size={30} /></div>
                    <h3>{phase === 'failed' ? 'Cloud session ended' : 'Cloud play unavailable'}</h3>
                    <p className="cloud-sub">
                      {message ||
                        'No cloud session is available. A runner may be offline, or this network may not reach the cloud services. Try again when a runner and the required services are reachable.'}
                    </p>
                    <div className="cloud-actions">
                      <button type="button" className="btn btn-outline btn-lg" onClick={retry}>
                        <RefreshCw size={16} /> Try cloud again
                      </button>
                      <button type="button" className="btn btn-ghost-dark btn-lg" onClick={closeModal}>Close</button>
                    </div>
                  </>
                )}
              </div>
            )}

            {live && (
              <>
                <div className="cloud-live-bar">
                  <span><i className="pulse-dot" /> Live on {session?.node_name ?? 'Rewynd Cloud'}</span>
                  <span className="cloud-live-actions">
                    <button type="button" onClick={() => void toggleFullscreen()}>
                      <Maximize2 size={14} /> Fullscreen
                    </button>
                    <a href={session!.stream_url!} target="_blank" rel="noreferrer">
                      <ExternalLink size={14} /> Stream tab
                    </a>
                    <button type="button" onClick={closeModal}>End session</button>
                  </span>
                </div>
                <details className="cloud-diagnostics">
                  <summary>Connection details</summary>
                  <p>
                    {telemetry
                      ? `${telemetry.fps === null ? 'FPS unavailable' : `${telemetry.fps} FPS rendered`} · ${telemetry.encoder ?? 'encoder unavailable'} · video ${telemetry.video === null ? 'unknown' : telemetry.video ? 'on' : 'off'} · audio ${telemetry.audio === null ? 'unknown' : telemetry.audio ? 'on' : 'off'}${telemetry.fullColor === null ? '' : ` · full color ${telemetry.fullColor ? 'on' : 'off'}`}`
                      : streamLoaded
                        ? 'Selkies client loaded. Use its connection panel for transport and performance details; no browser telemetry sample has been received.'
                        : 'Loading the Selkies client… The host has already verified the real game client.'}
                  </p>
                  {telemetry && (
                    <p>
                      {[
                        telemetry.transport ? `Transport ${telemetry.transport}` : null,
                        telemetry.status ? `Connection ${telemetry.status}` : null,
                        telemetry.roundTripMs !== null ? `RTT ${telemetry.roundTripMs} ms` : null,
                        telemetry.role ? `Role ${telemetry.role}` : null,
                        telemetry.audioCodec ? `Audio ${telemetry.audioCodec}` : null,
                      ].filter(Boolean).join(' · ') || 'Transport and role have not been reported.'}
                    </p>
                  )}
                  {streamNotice && <p>{streamNotice}</p>}
                </details>
              </>
            )}
          </div>
        </div>
      )}
    </>
  );
}

export function CloudBadge() {
  const [status, setStatus] = useState<CloudStatus>(EMPTY_STATUS);
  useEffect(() => {
    if (!cloudConfigured) return;
    let cancelled = false;
    const load = async () => {
      const next = await fetchCloudStatus();
      if (!cancelled) setStatus(next);
    };
    void load();
    const timer = window.setInterval(load, 20000);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, []);

  return (
    <span className={`footer-cloud ${status.online > 0 ? 'is-online' : ''}`}>
      <Server size={13} />
      {status.online > 0
        ? `Rewynd Cloud · ${status.online} ${status.online === 1 ? 'runner' : 'runners'} online · ${status.freeSlots} free`
        : 'Rewynd Cloud · status unavailable'}
    </span>
  );
}
