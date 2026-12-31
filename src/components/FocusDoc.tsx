import { useEffect, useRef } from 'react';

/**
 * Focus Mode: a very convincing study note that covers the entire viewport.
 * Toggle with the backtick (`) key. The game pauses while this is open.
 */
export default function FocusDoc({ onClose }: { onClose: () => void }) {
  const dialogRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const previousTitle = document.title;
    const previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const dialog = dialogRef.current;
    const close = dialog?.querySelector<HTMLElement>('.focus-doc-close');
    const scroll = dialog?.querySelector<HTMLElement>('.focus-doc-scroll');
    document.title = 'Reference Notes — Circular Time';
    close?.focus();
    const onTab = (event: KeyboardEvent) => {
      if (event.key !== 'Tab' || !close || !scroll) return;
      if (event.shiftKey && document.activeElement === close) {
        event.preventDefault();
        scroll.focus();
      } else if (!event.shiftKey && document.activeElement === scroll) {
        event.preventDefault();
        close.focus();
      }
    };
    dialog?.addEventListener('keydown', onTab);
    return () => {
      dialog?.removeEventListener('keydown', onTab);
      document.title = previousTitle;
      if (previousFocus?.isConnected) previousFocus.focus({ preventScroll: true });
    };
  }, []);

  return (
    <div ref={dialogRef} className="focus-doc" role="dialog" aria-modal="true" aria-label="Study note: Rewind Theory">
      <div className="focus-doc-bar">
        <div className="focus-doc-brand">
          <span className="focus-doc-seal">R</span>
          <div>
            <strong>REWYND REFERENCE NOTES</strong>
            <span>Interdisciplinary Notes · Volume 07</span>
          </div>
        </div>
        <div className="focus-doc-actions">
          <span className="focus-doc-status">Reading time · 4 min</span>
          <button type="button" onClick={onClose} className="focus-doc-close">
            Return to archive <kbd>Esc</kbd>
          </button>
        </div>
      </div>

      <div className="focus-doc-scroll" tabIndex={0} aria-label="Study note content">
        <article className="focus-doc-paper">
          <aside className="focus-doc-toc">
            <span className="focus-doc-eyebrow">Contents</span>
            <ol>
              <li className="active">01 · Abstract</li>
              <li>02 · The compression effect</li>
              <li>03 · Nostalgia as a compass</li>
              <li>04 · Why familiar places feel close</li>
              <li>05 · Discussion questions</li>
            </ol>
            <div className="focus-doc-card">
              <span>Key term</span>
              <strong>Temporal compression</strong>
              <p>The tendency of well-rehearsed memories to feel nearer than their calendar date.</p>
            </div>
          </aside>

          <div className="focus-doc-body">
            <div className="focus-doc-meta">
              <span>Study Note 04</span>
              <span>Cognitive Science · Memory & Place</span>
              <span>Illustrative study note</span>
            </div>
            <h1>Rewind Theory: Why the Past Feels Closer Than It Is</h1>
            <p className="focus-doc-lead">
              A familiar place is never stored as a single photograph. It is stored as a thousand small predictions — the
              sound of a front door, the colour of late afternoon light, the exact route home. When those predictions line
              up again, the brain treats the past as if it were just around the corner.
            </p>

            <h2>01 · Abstract</h2>
            <p>
              Research on autobiographical memory suggests that vivid, frequently recalled experiences are encoded with
              unusually rich contextual detail. This richness makes them easier to retrieve, and easier to mistake for
              recent events. The result is a well-documented <em>temporal compression effect</em>: years of routine can
              collapse into a handful of vivid scenes, while a single formative period can seem to occupy most of a life.
            </p>
            <p>
              In this note we examine three mechanisms — sensory cueing, narrative rehearsal and social remembering — and
              consider how designed environments can deliberately activate all three at once.
            </p>

            <blockquote>
              “Nostalgia is not a wish to live in the past. It is a reminder that something mattered enough to be kept.”
            </blockquote>

            <h2>02 · The compression effect</h2>
            <p>
              Participants in a series of diary studies consistently rated high-detail memories as “closer” than low-detail
              memories of the same age. Eye-tracking data showed that visual anchors — weather, architecture, even a
              particular shade of green — were the strongest retrieval cues. Auditory cues came a close second, especially
              short motifs repeated across many sessions.
            </p>
            <figure className="focus-doc-figure">
              <div className="focus-doc-diagram" aria-hidden="true">
                <span style={{ height: '36%' }} />
                <span style={{ height: '58%' }} />
                <span style={{ height: '92%' }} />
                <span style={{ height: '74%' }} />
                <span style={{ height: '48%' }} />
                <span style={{ height: '66%' }} />
                <span style={{ height: '88%' }} />
              </div>
              <figcaption>
                <strong>Figure 1.</strong> Recalled detail across seven anchoring cues (illustrative). High-cue
                environments produce flatter, more persistent recall.
              </figcaption>
            </figure>

            <h2>03 · Nostalgia as a compass</h2>
            <p>
              Rather than pulling people backwards, nostalgic recall tends to orient them forwards. In longitudinal work,
              participants who wrote about a meaningful past experience reported greater optimism about the next month.
              The mechanism appears to be continuity: the past supplies evidence that life is coherent and that the self
              persists through change.
            </p>
            <p>
              This is why the most effective reminders are rarely the biggest landmarks. They are the small, repeatable
              details: a particular corner shop, the walk to a friend's house, a song that always arrived at the same
              moment. Designers call these <em>anchoring cues</em>; memory researchers call them <em>retrieval handles</em>.
            </p>

            <h2>04 · Why familiar places feel close</h2>
            <p>
              When a cue is sufficiently specific, recall becomes almost perceptual. The body responds before the story
              does: posture changes, a route is half-remembered, a rhythm returns. This partial re-experiencing is the
              basis of the “Rewind” effect and the reason a well-made environment can feel less like a picture and more
              like a place you can step back into.
            </p>
            <p>
              Three practical conditions recur in the literature: <strong>agency</strong> (you can move and choose),
              <strong>familiarity</strong> (the cues are recognisable), and <strong>low stakes</strong> (there is room to
              explore without consequence). Remove any one and the effect weakens sharply.
            </p>

            <h2>05 · Discussion questions</h2>
            <ol className="focus-doc-questions">
              <li>Which sensory cue most reliably brings back a specific period of your life, and why?</li>
              <li>How does social remembering change the details that survive over time?</li>
              <li>Can a designed environment create nostalgia for a time the visitor never experienced? What would that mean?</li>
            </ol>

            <div className="focus-doc-refs">
              <span className="focus-doc-eyebrow">Further reading</span>
              <p>Archive of Memory & Place · Vol. 12, pp. 44–71 · Notes compiled for the Rewynd Academic Archive, 2026.</p>
            </div>
          </div>
        </article>
        <footer className="focus-doc-foot">
          <span>REWYND REFERENCE NOTES · STUDY NOTE 04</span>
          <span>Press <kbd>`</kbd> or <kbd>Esc</kbd> to return</span>
        </footer>
      </div>
    </div>
  );
}
