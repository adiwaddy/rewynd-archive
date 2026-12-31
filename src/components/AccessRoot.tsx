import { useCallback, useEffect, useState } from 'react';
import { ArrowRight, Check, NotebookPen, ShieldCheck } from 'lucide-react';
import Experience from '../App';

const NOTES_KEY = 'rewynd.study.notes';
const TASKS_KEY = 'rewynd.study.tasks';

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

function hasStudyLink(): boolean {
  try {
    const params = new URLSearchParams(window.location.search);
    return params.get('study') === '1' || window.location.hash === '#study';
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
  // The real website is public by default. Study is an optional view, not a gate.
  const [studyOpen, setStudyOpen] = useState(hasStudyLink);
  const [notes, setNotes] = useState(loadNotes);
  const [tasks, setTasks] = useState<StudyTask[]>(loadTasks);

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

  const showExperience = useCallback(() => {
    setStudyOpen(false);
    try {
      const url = new URL(window.location.href);
      url.searchParams.delete('study');
      if (url.hash === '#study') url.hash = '';
      window.history.replaceState(null, '', url);
    } catch {
      /* The in-memory view still opens. */
    }
  }, []);

  const showIndex = useCallback(() => {
    setStudyOpen(true);
    try {
      const url = new URL(window.location.href);
      url.searchParams.delete('play');
      url.searchParams.delete('autoplay');
      url.searchParams.set('study', '1');
      url.hash = '';
      window.history.replaceState(null, '', url);
    } catch {
      /* The in-memory workspace still opens. */
    }
  }, []);

  /* Shift+R returns to the public site without hijacking typing in a field. */
  useEffect(() => {
    if (!studyOpen) return;
    const onKey = (event: KeyboardEvent) => {
      if (!event.shiftKey || event.ctrlKey || event.metaKey || event.altKey || event.code !== 'KeyR') return;
      const target = event.target as HTMLElement | null;
      if (target?.closest('input, textarea, select, [contenteditable="true"]')) return;
      event.preventDefault();
      showExperience();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [studyOpen, showExperience]);

  if (!studyOpen) return <Experience onShowIndex={showIndex} />;

  const today = new Intl.DateTimeFormat('en', { weekday: 'long', month: 'long', day: 'numeric' }).format(new Date());
  const completedTasks = tasks.filter((task) => task.done).length;

  return (
    <div className="access-shell">
      <a className="skip-link" href="#access-main">Skip to study workspace</a>
      <header className="access-header">
        <span className="access-brand"><span>R</span> Rewynd <em>Study</em></span>
        <button type="button" className="access-header-home" onClick={showExperience}>
          Rewynd home <ArrowRight size={14} aria-hidden="true" />
        </button>
        <span className="access-header-meta">{today}</span>
      </header>

      <main id="access-main" className="access-main">
        <div className="access-workspace">
          <div className="access-intro">
            <span className="access-eyebrow">Optional study workspace · Saved locally</span>
            <h1>Make room<br />to think.</h1>
            <p>
              Keep working notes and a small study plan in one quiet place. These tools need no account or cloud sync.
              The Rewynd website is already public; you never need to unlock it to browse, download, or connect play.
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
            <span className="access-lock"><ArrowRight size={17} aria-hidden="true" /></span>
            <div>
              <span>Public website</span>
              <h2 id="access-title">Rewynd is open</h2>
            </div>
            <span className="access-status">PUBLIC</span>
          </div>

          <ol className="access-steps">
            <li><span>01</span>Open the site directly. There is no keyword, sign-in, or access gate.</li>
            <li><span>02</span>Choose a season, download the desktop Launcher, or connect local Play.</li>
            <li><span>03</span>Approve the exact website origin in Rewynd Launcher before local control.</li>
          </ol>

          <button type="button" className="access-primary" onClick={showExperience}>
            <span>Open Rewynd</span>
            <span className="access-shortcut"><ArrowRight size={15} aria-hidden="true" /></span>
          </button>

          <div className="access-notes access-public-note">
            <span>Connection notes</span>
            <p>
              Local Play uses the installed real Engine on macOS or Windows. The native Launcher must approve this
              website origin before Chrome can connect. Phones and tablets cannot run that desktop client; GPU streaming
              is a separate, explicitly selected path only when a real runner is available.
            </p>
          </div>

          <div className="access-privacy access-card-privacy">
            <ShieldCheck size={16} aria-hidden="true" />
            <span>
              Public browsing and study tools are not authentication. Existing Launcher approval, CSRF protection,
              session capabilities, and cloud quota checks remain in place.
            </span>
          </div>
          <div className="access-core-note">
            <Check size={15} aria-hidden="true" />
            Local play can work offline after Engine setup and required season data are present. Browser shell caching remains subject to browser policy.
          </div>
        </section>
      </main>

      <footer className="access-footer">
        <span>Rewynd Study</span>
        <button type="button" className="access-footer-home" onClick={showExperience}>
          Back to the public Rewynd site <ArrowRight size={13} aria-hidden="true" />
        </button>
        <span>No sign-in · Notes and checklist stay on this device</span>
      </footer>
    </div>
  );
}
