import { lazy, Suspense, useEffect, useState } from 'react';
import { ArrowRight, Check, LockKeyhole, ShieldCheck } from 'lucide-react';

const ACCESS_KEY = 'rewynd.webAccess';
const ACCESS_WORD = 'OPEN';

const Experience = lazy(() => import('../App'));

function hasDirectSessionLink(): boolean {
  try {
    const params = new URLSearchParams(window.location.search);
    return params.get('play') === '1' || params.get('autoplay') === '1';
  } catch {
    return false;
  }
}

function hasSavedAccess(): boolean {
  if (hasDirectSessionLink()) return true;
  try {
    return window.localStorage.getItem(ACCESS_KEY) === '1';
  } catch {
    return false;
  }
}

export default function AccessRoot() {
  const [unlocked, setUnlocked] = useState(hasSavedAccess);
  const [instructionsOpen, setInstructionsOpen] = useState(false);
  const [word, setWord] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    if (!unlocked) return;
    try {
      window.localStorage.setItem(ACCESS_KEY, '1');
    } catch {
      /* Access still works when browser storage is unavailable. */
    }
  }, [unlocked]);

  const unlock = () => {
    if (word.trim().toUpperCase() !== ACCESS_WORD) {
      setError('Enter the word shown in the instructions, then try again.');
      return;
    }
    setError('');
    setUnlocked(true);
  };

  const showIndex = () => {
    try {
      window.localStorage.removeItem(ACCESS_KEY);
      const url = new URL(window.location.href);
      url.searchParams.delete('play');
      url.searchParams.delete('autoplay');
      window.history.replaceState(null, '', url);
    } catch {
      /* The in-memory index still opens. */
    }
    setInstructionsOpen(false);
    setWord('');
    setError('');
    setUnlocked(false);
  };

  if (unlocked) {
    return (
      <Suspense
        fallback={(
          <div className="access-loading" role="status">
            <span className="access-loading-mark" aria-hidden="true">R</span>
            <span>Opening web access…</span>
          </div>
        )}
      >
        <Experience onShowIndex={showIndex} />
      </Suspense>
    );
  }

  return (
    <div className="access-shell">
      <a className="skip-link" href="#access-main">Skip to access notes</a>
      <header className="access-header">
        <span className="access-brand"><span>R</span> Rewynd <em>Index</em></span>
        <span className="access-header-meta">Reference 01 · Web access</span>
      </header>

      <main id="access-main" className="access-main">
        <div className="access-intro">
          <span className="access-eyebrow">Independent reference · Local index</span>
          <h1>Start with<br />the index.</h1>
          <p>
            A quiet landing for the interactive collection. Web access is locked until you follow the
            short instructions — no account, email or password is needed.
          </p>
          <div className="access-privacy">
            <ShieldCheck size={17} aria-hidden="true" />
            <span>
              The unlock is saved only in this browser when storage is available. It is a display
              preference, not authentication or a way to bypass network policy.
            </span>
          </div>
        </div>

        <section className="access-card" aria-labelledby="access-title">
          <div className="access-card-head">
            <span className="access-lock"><LockKeyhole size={17} aria-hidden="true" /></span>
            <div>
              <span>Session access</span>
              <h2 id="access-title">Locked by default</h2>
            </div>
            <span className="access-status">LOCKED</span>
          </div>

          <ol className="access-steps">
            <li><span>01</span>Open the access instructions.</li>
            <li><span>02</span>Read the connection notes and enter the word shown.</li>
            <li><span>03</span>Unlock the interactive web controls.</li>
          </ol>

          {!instructionsOpen ? (
            <button type="button" className="access-primary" onClick={() => setInstructionsOpen(true)}>
              View access instructions <ArrowRight size={17} aria-hidden="true" />
            </button>
          ) : (
            <div className="access-instructions">
              <div className="access-notes">
                <span>Connection notes</span>
                <p>
                  Interactive mode offers browser play and optional cloud sessions. Browser play runs on this device.
                  Cloud sessions need the session service and stream host to be reachable. Network filters vary, so
                  access is never guaranteed; this page does not circumvent a firewall or filter.
                </p>
              </div>
              <div className="access-word-note">
                <span>Instruction word</span>
                <strong>{ACCESS_WORD}</strong>
                <p>Type the word above, then select <strong>Unlock web access</strong>.</p>
              </div>
              <form
                className="access-form"
                onSubmit={(event) => {
                  event.preventDefault();
                  unlock();
                }}
              >
                <label htmlFor="access-word">Instruction word</label>
                <div className="access-input-row">
                  <input
                    id="access-word"
                    value={word}
                    onChange={(event) => {
                      setWord(event.target.value);
                      setError('');
                    }}
                    placeholder="Type OPEN"
                    autoComplete="off"
                    autoCapitalize="characters"
                    spellCheck={false}
                    maxLength={12}
                    aria-describedby={error ? 'access-error' : undefined}
                    aria-invalid={Boolean(error)}
                  />
                  <button type="submit" className="access-primary">Unlock web access</button>
                </div>
                {error && <p id="access-error" className="access-error" role="alert">{error}</p>}
              </form>
              <button
                type="button"
                className="access-secondary"
                onClick={() => {
                  setInstructionsOpen(false);
                  setWord('');
                  setError('');
                }}
              >
                Close instructions
              </button>
            </div>
          )}

          <div className="access-core-note">
            <Check size={15} aria-hidden="true" />
            First connection required. Cached content may be available offline afterward, subject to browser policy.
          </div>
        </section>
      </main>

      <footer className="access-footer">
        <span>Rewynd Index</span>
        <span>No sign-in · No tracking in this access flow</span>
      </footer>
    </div>
  );
}
