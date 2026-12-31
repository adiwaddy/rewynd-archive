import { lazy, Suspense, useEffect, useState } from 'react';
import { ArrowRight, Check, LockKeyhole, NotebookPen, ShieldCheck } from 'lucide-react';

const ACCESS_KEY = 'rewynd.webAccess';
const NOTES_KEY = 'rewynd.study.notes';
const TASKS_KEY = 'rewynd.study.tasks';
const ACCESS_WORD = 'OPEN';

const Experience = lazy(() => import('../App'));

interface StudyTask {
  id: string;
  text: string;
  done: boolean;
}

const DEFAULT_TASKS: StudyTask[] = [
  { id: 'review', text: 'Review the key concepts', done: false },
  { id: 'summary', text: 'Write a short summary in your own words', done: false },
  { id: 'questions', text: 'Note questions for the next class', done: false },
];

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

function loadNotes(): string {
  try {
    return window.localStorage.getItem(NOTES_KEY) ?? '';
  } catch {
    return '';
  }
}

function loadTasks(): StudyTask[] {
  try {
    const stored = window.localStorage.getItem(TASKS_KEY);
    if (!stored) return DEFAULT_TASKS;
    const parsed = JSON.parse(stored) as unknown;
    if (!Array.isArray(parsed)) return DEFAULT_TASKS;
    const tasks = parsed.filter((item): item is StudyTask => (
      Boolean(item) && typeof item === 'object'
      && typeof (item as StudyTask).id === 'string'
      && typeof (item as StudyTask).text === 'string'
      && typeof (item as StudyTask).done === 'boolean'
    ));
    return tasks.length ? tasks : DEFAULT_TASKS;
  } catch {
    return DEFAULT_TASKS;
  }
}

export default function AccessRoot() {
  const [unlocked, setUnlocked] = useState(hasSavedAccess);
  const [startCloudOnOpen, setStartCloudOnOpen] = useState(false);
  const [instructionsOpen, setInstructionsOpen] = useState(false);
  const [word, setWord] = useState('');
  const [error, setError] = useState('');
  const [notes, setNotes] = useState(loadNotes);
  const [tasks, setTasks] = useState<StudyTask[]>(loadTasks);

  useEffect(() => {
    if (!unlocked) return;
    try {
      window.localStorage.setItem(ACCESS_KEY, '1');
    } catch {
      /* Access still works when browser storage is unavailable. */
    }
  }, [unlocked]);

  useEffect(() => {
    try {
      window.localStorage.setItem(NOTES_KEY, notes);
    } catch {
      /* Notes still work for this tab when storage is unavailable. */
    }
  }, [notes]);

  useEffect(() => {
    try {
      window.localStorage.setItem(TASKS_KEY, JSON.stringify(tasks));
    } catch {
      /* Checklist changes still work for this tab when storage is unavailable. */
    }
  }, [tasks]);

  /* Shift+R opens the documented access flow without hijacking typing in a field. */
  useEffect(() => {
    if (unlocked) return;
    const onKey = (event: KeyboardEvent) => {
      if (!event.shiftKey || event.ctrlKey || event.metaKey || event.altKey || event.code !== 'KeyR') return;
      const target = event.target as HTMLElement | null;
      if (target?.closest('input, textarea, select, [contenteditable="true"]')) return;
      event.preventDefault();
      setInstructionsOpen(true);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [unlocked]);

  useEffect(() => {
    if (!instructionsOpen || unlocked) return;
    document.getElementById('access-word')?.focus();
  }, [instructionsOpen, unlocked]);

  const unlock = () => {
    if (word.trim().toUpperCase() !== ACCESS_WORD) {
      setError('Enter the word shown in the instructions, then try again.');
      return;
    }
    setError('');
    setStartCloudOnOpen(true);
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
      /* The in-memory workspace still opens. */
    }
    setStartCloudOnOpen(false);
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
        <Experience onShowIndex={showIndex} startCloudOnOpen={startCloudOnOpen} />
      </Suspense>
    );
  }

  const today = new Intl.DateTimeFormat('en', { weekday: 'long', month: 'long', day: 'numeric' }).format(new Date());
  const completedTasks = tasks.filter((task) => task.done).length;

  return (
    <div className="access-shell">
      <a className="skip-link" href="#access-main">Skip to study workspace</a>
      <header className="access-header">
        <span className="access-brand"><span>R</span> Rewynd <em>Study</em></span>
        <span className="access-header-meta">{today}</span>
      </header>

      <main id="access-main" className="access-main">
        <div className="access-workspace">
          <div className="access-intro">
            <span className="access-eyebrow">Study workspace · Saved locally</span>
            <h1>Make room<br />to think.</h1>
            <p>
              Keep working notes and a small study plan in one quiet place. Your notes and checklist are usable before
              you unlock anything, with no account or cloud sync required.
            </p>
          </div>

          <div className="study-tools">
            <section className="study-panel study-notes" aria-labelledby="study-notes-title">
              <div className="study-panel-head">
                <span className="study-panel-icon"><NotebookPen size={16} aria-hidden="true" /></span>
                <div>
                  <span>Working notes</span>
                  <h2 id="study-notes-title">Notes for this session</h2>
                </div>
              </div>
              <textarea
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
                placeholder="Write a summary, capture a question, or plan your next study block…"
                aria-label="Study notes"
                maxLength={12000}
              />
              <div className="study-panel-foot">
                <span>{notes.length ? `${notes.length} characters` : 'Start with one useful sentence'}</span>
                <span>Saved on this device</span>
              </div>
            </section>

            <section className="study-panel study-plan" aria-labelledby="study-plan-title">
              <div className="study-panel-head">
                <div>
                  <span>Study plan</span>
                  <h2 id="study-plan-title">Three things to move forward</h2>
                </div>
                <span className="study-progress">{completedTasks} / {tasks.length}</span>
              </div>
              <div className="study-task-list">
                {tasks.map((task) => (
                  <button
                    key={task.id}
                    type="button"
                    className={`study-task ${task.done ? 'done' : ''}`}
                    aria-pressed={task.done}
                    onClick={() => setTasks((current) => current.map((item) => (
                      item.id === task.id ? { ...item, done: !item.done } : item
                    )))}
                  >
                    <span className="study-check">{task.done && <Check size={13} aria-hidden="true" />}</span>
                    <span>{task.text}</span>
                  </button>
                ))}
              </div>
              <p className="study-plan-note">Select a task to mark it complete. Your progress stays in this browser.</p>
            </section>
          </div>
        </div>

        <section className="access-card" aria-labelledby="access-title">
          <div className="access-card-head">
            <span className="access-lock"><LockKeyhole size={17} aria-hidden="true" /></span>
            <div>
              <span>Session access</span>
              <h2 id="access-title">Rewynd is locked</h2>
            </div>
            <span className="access-status">LOCKED</span>
          </div>

          <ol className="access-steps">
            <li><span>01</span>Select the access button or press <kbd>Shift</kbd> + <kbd>R</kbd>.</li>
            <li><span>02</span>Read the connection notes and enter the word shown.</li>
            <li><span>03</span>Continue to the local-first real Engine connector.</li>
          </ol>

          {!instructionsOpen ? (
            <button type="button" className="access-primary" onClick={() => setInstructionsOpen(true)}>
              <span>Session access</span>
              <span className="access-shortcut"><kbd>Shift</kbd><kbd>R</kbd><ArrowRight size={15} aria-hidden="true" /></span>
            </button>
          ) : (
            <div className="access-instructions">
              <div className="access-notes">
                <span>Connection notes</span>
                <p>
                  Unlocking opens local play. On a supported Mac or PC, Chrome connects to Rewynd Launcher, asks you to
                  approve this website origin, and opens the full Engine on your device without remote video. Devices that
                  cannot run the client can explicitly choose GPU streaming, which needs the cloud service and stream host.
                  Network filters vary; this page never bypasses one or silently substitutes another game.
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

          <div className="access-privacy access-card-privacy">
            <ShieldCheck size={16} aria-hidden="true" />
            <span>
              The unlock is a browser display preference, not authentication or a network bypass. It is remembered on
              this device when storage is available.
            </span>
          </div>
          <div className="access-core-note">
            <Check size={15} aria-hidden="true" />
            Local play works offline after Engine setup and required season data are present. Browser shell caching remains subject to browser policy.
          </div>
        </section>
      </main>

      <footer className="access-footer">
        <span>Rewynd Study</span>
        <span>No sign-in · Notes and checklist stay on this device</span>
      </footer>
    </div>
  );
}
