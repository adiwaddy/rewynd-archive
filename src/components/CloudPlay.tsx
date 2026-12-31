import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ArrowUpRight, Check, Cloud, CloudOff, ExternalLink, LoaderCircle, Maximize2, RefreshCw, Server, X,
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

type Phase = 'idle' | 'checking' | 'allocating' | 'waiting' | 'live' | 'offline' | 'failed';

interface StreamTelemetry {
  fps: number | null;
  encoder: string | null;
  video: boolean | null;
  audio: boolean | null;
  fullColor: boolean | null;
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
  const [streamNotice, setStreamNotice] = useState('');
  const [telemetry, setTelemetry] = useState<StreamTelemetry | null>(null);
  const iframeRef = useRef<HTMLIFrameElement>(null);
  const modalRef = useRef<HTMLDivElement>(null);
  const sessionRef = useRef<CloudSession | null>(null);
  const lastLaunchRequestRef = useRef(0);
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
    if (!open || !session?.id) return;
    if (session.status === 'ended' || session.status === 'failed') return;
    const id = session.id;
    const accessToken = accessTokenRef.current;
    if (!accessToken) return;
    void refreshSession(id, accessToken);
    const timer = window.setInterval(() => {
      void refreshSession(id, accessToken);
    }, 1500);
    return () => window.clearInterval(timer);
  }, [open, session?.id, session?.status, refreshSession]);

  /* A live process is not enough: prove that the browser is still present. */
  useEffect(() => {
    if (!open || !session?.id) return;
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
  }, [open, session?.id, session?.status, refreshSession]);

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
    if (generation !== launchGenerationRef.current) return;
    if (!result.ok || !result.session || !result.access_token) {
      setPhase('offline');
      setMessage(
        result.reason === 'busy'
          ? 'Every cloud runner is busy right now.'
          : result.reason === 'not-configured'
            ? 'Cloud play is not configured on this build.'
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

  /* Study-workspace and site play actions all allocate a real cloud session. */
  useEffect(() => {
    if (!launchRequest || launchRequest === lastLaunchRequestRef.current) return;
    lastLaunchRequestRef.current = launchRequest;
    void launchCloud();
  }, [launchRequest, launchCloud]);

  const retry = useCallback(() => {
    void launchCloud();
  }, [launchCloud]);

  const online = status.freeSlots > 0;
  const live = phase === 'live' && isSafeStreamUrl(session?.stream_url);
  const currentStep = stepIndex(session?.status);
  const waiting = phase === 'checking' || phase === 'allocating' || phase === 'waiting';

  useEffect(() => {
    if (!live || !session?.stream_url) return;
    const streamOrigin = new URL(session.stream_url).origin;
    const requestStats = () => {
      iframeRef.current?.contentWindow?.postMessage({ type: 'getStats' }, streamOrigin);
    };
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== streamOrigin || event.source !== iframeRef.current?.contentWindow) return;
      const message = event.data as { type?: unknown; data?: Record<string, unknown> } | null;
      if (!message || message.type !== 'stats' || !message.data || typeof message.data !== 'object') return;
      const data = message.data;
      const fps = Number(data.clientFps);
      setTelemetry({
        fps: Number.isFinite(fps) && fps >= 0 ? Math.round(fps) : null,
        encoder: typeof data.encoderName === 'string' ? data.encoderName.slice(0, 40) : null,
        video: typeof data.isVideoPipelineActive === 'boolean' ? data.isVideoPipelineActive : null,
        audio: typeof data.isAudioPipelineActive === 'boolean' ? data.isAudioPipelineActive : null,
        fullColor: typeof data.video_fullcolor === 'boolean' ? data.video_fullcolor : null,
      });
    };
    window.addEventListener('message', onMessage);
    // Cross-origin Selkies clients deliberately reject dashboard requests. Poll
    // only when a reverse proxy gives the site and stream the same origin;
    // otherwise the built-in connection panel can still supply stats messages.
    const timer = window.location.origin === streamOrigin
      ? window.setInterval(requestStats, 2000)
      : null;
    if (window.location.origin === streamOrigin) requestStats();
    return () => {
      window.removeEventListener('message', onMessage);
      if (timer !== null) window.clearInterval(timer);
    };
  }, [live, session?.id, session?.stream_url]);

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
      <div className="cloud-play">
        <button type="button" className="btn btn-cloud btn-xl" onClick={() => void launchCloud()}>
          <Cloud size={18} />
          <span>Play the real Engine in Chrome</span>
          <span className="btn-arrow"><ArrowUpRight size={18} /></span>
        </button>
        <span className={`cloud-pill ${online ? 'is-online' : ''}`}>
          <i className="pulse-dot" />
          {!cloudConfigured
            ? 'Cloud not configured'
            : online
              ? `${status.freeSlots} cloud ${status.freeSlots === 1 ? 'slot' : 'slots'} free right now`
              : 'Cloud unavailable · check connection'}
        </span>
      </div>

      {open && (
        <div className="cloud-overlay" role="dialog" aria-modal="true" aria-label="Rewynd Cloud play">
          <div ref={modalRef} className={`cloud-modal ${live ? 'is-live' : ''}`}>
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
                  onLoad={() => setStreamLoaded(true)}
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
