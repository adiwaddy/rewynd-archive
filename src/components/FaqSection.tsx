import { ArrowUpRight, ChevronDown, Focus } from 'lucide-react';

const FAQS = [
  {
    q: 'Is Rewynd really free?',
    a: 'Yes. Every era, every match and every launcher build is free. There are no accounts, no ads, no paid tiers and no “premium storm”. Career progress is stored on your own device.',
  },
  {
    q: 'Do I need a gaming PC to play in the browser?',
    a: 'No. Rewynd Web runs on WebGL and loads in a few seconds on a normal laptop or Chromebook. It plays best with a keyboard and mouse on a desktop or laptop screen, and the launcher bundles the same arena for offline sessions.',
  },
  {
    q: 'What exactly does Focus Mode do?',
    a: 'Press the backtick key (`) at any time. The arena is swapped for a full-page study note on memory and place, the page title changes to a neutral archive title, and the match is paused. Press ` or Esc to come straight back. If you switch browser tabs during a match, Rewynd pauses for you and shows the note when you return.',
  },
  {
    q: 'Will it be unblocked at school?',
    a: 'Rewynd is built to behave like a study tool: one small static page, no external CDNs, a neutral “Interactive Archive” title, a bookish favicon and an installable offline app shell. That avoids most keyword and CDN blocks, but every school filter is different — no site can promise it will never be blocked. The launcher works fully offline if the web is locked down.',
  },
  {
    q: 'Does it work offline?',
    a: 'Yes. After your first visit, the web app is cached by a service worker and can launch from your browser with no connection. The desktop launcher ships with the complete arena on board, so it is offline from the very first drop.',
  },
  {
    q: 'Is Rewynd affiliated with any game publisher?',
    a: 'No. Rewynd is an independent, from-scratch love letter to the golden era of battle royale. All product names, logos and brands are the property of their respective owners.',
  },
];

export default function FaqSection({ onFocus }: { onFocus: () => void }) {
  return (
    <section id="faq" className="section faq-section">
      <div className="faq-intro">
        <span className="kicker lime">05 / Good questions</span>
        <h2>Before you<br /><em>drop in.</em></h2>
        <p>Everything worth knowing about the arena, the launcher and the very convincing study notes.</p>
        <div className="faq-card">
          <span className="faq-card-icon"><Focus size={18} /></span>
          <div>
            <strong>One key. Instant alibi.</strong>
            <p>Try Focus Mode right now — it closes again with <kbd>Esc</kbd>.</p>
          </div>
          <button type="button" onClick={onFocus} aria-label="Open Focus Mode"><ArrowUpRight size={18} /></button>
        </div>
      </div>
      <div className="faq-list">
        {FAQS.map((item, i) => (
          <details key={item.q} open={i === 0}>
            <summary>
              <span className="faq-num">{String(i + 1).padStart(2, '0')}</span>
              <span>{item.q}</span>
              <ChevronDown size={18} className="faq-chevron" />
            </summary>
            <p>{item.a}</p>
          </details>
        ))}
      </div>
    </section>
  );
}
