import { useCallback, useEffect, useRef, useState } from 'react';
import { ArrowUpRight, Cloud, Download, HardDrive, LoaderCircle, MonitorPlay, Play } from 'lucide-react';
import {
  connectLocalBridge,
  detectLocalBridge,
  installLocalEngine,
  LocalPlayError,
  playLocalEngine,
  type LocalEngineStatus,
} from '../lib/local-play';

type Phase = 'checking' | 'unavailable' | 'unpaired' | 'pairing' | 'ready' | 'busy' | 'failed';
type Intent = 'connect' | 'install' | 'play';

interface LocalPlayProps {
  eraId: number;
  eraName: string;
  onCloudFallback: () => void;
  launchRequest?: number;
}

export default function LocalPlay({ eraId, eraName, onCloudFallback, launchRequest = 0 }: LocalPlayProps) {
  const [phase, setPhase] = useState<Phase>('checking');
  const [engine, setEngine] = useState<LocalEngineStatus | null>(null);
  const [message, setMessage] = useState('Chrome controls the real client; the game renders on this device.');
  const controllerRef = useRef<AbortController | null>(null);
  const lastLaunchRequestRef = useRef(0);

  const refresh = useCallback(async (announce = false) => {
    try {
      const result = await detectLocalBridge();
      setEngine(result.engine);
      setPhase(result.paired ? 'ready' : 'unpaired');
      if (result.paired && announce) setMessage('Local session approved. Career, locker and backend files stay in the real Engine.');
      return result.paired;
    } catch (error) {
      if (error instanceof LocalPlayError && error.code !== 'launcher_unavailable') {
        setPhase('failed');
        setMessage(error.message);
      } else {
        setPhase('unavailable');
        setMessage('Rewynd Launcher is not running. Connect to start it through the rewynd:// protocol.');
      }
      return false;
    }
  }, []);

  const connect = useCallback(async (intent: Intent = 'connect') => {
    controllerRef.current?.abort();
    const controller = new AbortController();
    controllerRef.current = controller;
    setPhase('pairing');
    setMessage('Approve this exact Chrome origin in Rewynd Launcher. Nothing is approved silently.');
    try {
      const status = await connectLocalBridge(intent, controller.signal);
      setEngine(status);
      setPhase('ready');
      if (intent === 'play' && status.supported) {
        setPhase('busy');
        if (status.installed) {
          await playLocalEngine(eraId);
          setMessage('The real Engine is open with your chosen installed season. Use its Library to switch builds.');
        } else {
          await installLocalEngine();
          setMessage('Engine installation started in Rewynd Launcher. Keep the launcher open.');
        }
        const latest = await detectLocalBridge();
        if (latest.engine) setEngine(latest.engine);
      } else {
        setMessage('Local session approved. Career, locker and backend files stay in the real Engine.');
      }
    } catch (error) {
      if (error instanceof LocalPlayError && error.code === 'cancelled') return;
      setPhase('failed');
      setMessage(error instanceof Error ? error.message : 'The local launcher could not be paired.');
    } finally {
      if (controllerRef.current === controller) controllerRef.current = null;
    }
  }, [eraId]);

  useEffect(() => {
    void refresh(true);
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible' && !controllerRef.current) void refresh();
    }, 20_000);
    return () => {
      window.clearInterval(timer);
      controllerRef.current?.abort();
    };
  }, [connect, refresh]);

  const install = async () => {
    setPhase('busy');
    setMessage('Starting the real local Engine installer…');
    try {
      const result = await installLocalEngine();
      setMessage(result.openedDownload
        ? 'The verified Engine package download opened. Finish the guided Windows install, then return here.'
        : 'Engine installation started in Rewynd Launcher. Keep the launcher open.');
      await refresh();
    } catch (error) {
      setPhase('failed');
      setMessage(error instanceof Error ? error.message : 'The local installer could not start.');
    }
  };

  const play = async () => {
    setPhase('busy');
    setMessage(`Opening the real Rewynd Engine for ${eraName}…`);
    try {
      await playLocalEngine(eraId);
      setPhase('ready');
      setMessage('The real Engine is open with your chosen installed season. Use its Library to switch builds.');
      await refresh();
    } catch (error) {
      setPhase('failed');
      setMessage(error instanceof Error ? error.message : 'The real Engine could not open.');
    }
  };

  useEffect(() => {
    if (!launchRequest || launchRequest === lastLaunchRequestRef.current) return;
    if (phase === 'checking' || phase === 'pairing' || phase === 'busy') return;
    lastLaunchRequestRef.current = launchRequest;
    if (phase === 'ready' && engine) {
      if (!engine.supported) {
        onCloudFallback();
      } else if (engine.installed) {
        void play();
      } else {
        void install();
      }
    } else {
      void connect('play');
    }
  }, [launchRequest, phase, engine, connect, onCloudFallback]);

  const primary = () => {
    if (phase === 'unavailable' || phase === 'unpaired' || phase === 'failed') return connect('connect');
    if (phase !== 'ready' || !engine?.supported) return undefined;
    return engine.installed ? play() : install();
  };

  const installedSeasons = engine?.seasons.filter((season) => season.installed) ?? [];
  const selectedSeason = installedSeasons.find((season) => season.selected) ?? installedSeasons[0];
  const waiting = phase === 'checking' || phase === 'pairing' || phase === 'busy';
  const online = phase === 'ready' && engine?.supported;
  let label = 'Checking local Engine…';
  if (phase === 'unavailable' || phase === 'unpaired' || phase === 'failed') label = 'Connect local Engine';
  else if (phase === 'pairing') label = 'Approve in Rewynd Launcher…';
  else if (phase === 'busy') label = 'Working with local launcher…';
  else if (phase === 'ready' && engine?.supported) label = engine.installed ? 'Open the real Rewynd Engine' : 'Install the real Rewynd Engine';
  else if (phase === 'ready') label = 'Local client unavailable on this device';
  else if (phase === 'checking') label = 'Checking local Engine…';

  return (
    <div className="local-play">
      <div className="cloud-play local-play-row">
        <button type="button" className="btn btn-cloud btn-xl local-play-primary" onClick={() => void primary()} disabled={waiting || (phase === 'ready' && !engine?.supported)}>
          {waiting ? <LoaderCircle size={18} className="local-spinner" /> : engine?.installed && phase === 'ready' ? <Play size={18} fill="currentColor" /> : <Download size={18} />}
          <span>{label}</span>
          <span className="btn-arrow"><ArrowUpRight size={18} /></span>
        </button>
        <span className={`cloud-pill ${online ? 'is-online' : ''}`}>
          <i className="pulse-dot" />
          {phase === 'checking' && 'Local-first · no stream needed'}
          {phase === 'pairing' && 'Native approval required'}
          {phase === 'unavailable' && 'Launcher not running'}
          {phase === 'unpaired' && 'Launcher found · pairing needed'}
          {phase === 'failed' && 'Local connection needs attention'}
          {phase === 'ready' && engine?.supported && (engine.installed ? `Engine ${engine.version ?? ''} installed` : 'Engine not installed')}
          {phase === 'ready' && !engine?.supported && 'Use GPU streaming on this device'}
        </span>
      </div>

      <div className="local-play-status" role="status" aria-live="polite">
        <MonitorPlay size={16} aria-hidden="true" />
        <span>{message}</span>
      </div>

      {engine && (
        <div className="local-play-facts">
          <span><HardDrive size={13} /> {installedSeasons.length} local season {installedSeasons.length === 1 ? 'build' : 'builds'} detected</span>
          <span>{engine.offlineReady ? 'Offline build detected' : 'Install/link a season in Engine'}</span>
          {engine.graphicsPreset === 'smooth' && <span>Smooth Mac · 60 FPS target · motion blur off · one BR server</span>}
          {selectedSeason && <span>Detected: {selectedSeason.name}</span>}
        </div>
      )}

      <button type="button" className="local-cloud-choice" onClick={onCloudFallback}>
        <Cloud size={14} /> Can’t run the real client? Use a real GPU stream instead
      </button>
    </div>
  );
}
