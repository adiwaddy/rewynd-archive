import { ArrowUpRight, ChevronDown, Focus } from 'lucide-react';

const FAQS = [
  {
    q: 'Is Rewynd really free?',
    a: 'Yes. Every era, CloudPlay session and launcher build is free to open. There are no accounts, ads or paid tiers on the website.',
  },
  {
    q: 'What does Chrome cloud play run?',
    a: 'CloudPlay starts the full Rewynd Engine on an available remote GPU and streams that live session into Chrome. There is no separate lightweight browser arena or substitute play path on the website.',
  },
  {
    q: 'Do I need a gaming PC to play in the browser?',
    a: 'No. The Engine runs on the assigned cloud runner, so an ordinary laptop or Chromebook can receive the stream. Stream quality and startup time depend on runner availability, network quality and browser policy.',
  },
  {
    q: 'What exactly does Focus Mode do?',
    a: 'Press the backtick key (`) to replace the site with a full-page study note on memory and place. Press ` or Esc to return. Focus Mode is a study view, not a cloud-session controller; end the CloudPlay session separately when you finish.',
  },
  {
    q: 'Will it work on a restrictive school network?',
    a: 'Maybe, but no website can guarantee that. Live play needs the configured Supabase service plus reachable stream signaling and WebRTC/TURN endpoints. If a required host or protocol is blocked, CloudPlay cannot create a usable session. The cached study workspace may still open, but the site does not offer a local arena or any circumvention service.',
  },
  {
    q: 'Does the study workspace work offline?',
    a: 'The opened app shell and content you have already loaded can be cached for offline use, subject to browser and device policy. Notes and checklist changes stay on your device. A live Engine cloud session always requires a connection.',
  },
  {
    q: 'Is Rewynd affiliated with any game publisher?',
    a: 'No. Rewynd is an independent project. All product names, logos and brands are the property of their respective owners.',
  },
];

export default function FaqSection({ onFocus }: { onFocus: () => void }) {
  return (
    <section id="faq" className="section faq-section">
      <div className="faq-intro">
        <span className="kicker lime">05 / Good questions</span>
        <h2>Before you<br /><em>drop in.</em></h2>
        <p>Everything worth knowing about CloudPlay, the launcher and the study workspace.</p>
        <div className="faq-card">
          <span className="faq-card-icon"><Focus size={18} /></span>
          <div>
            <strong>One key. Study view.</strong>
            <p>Open Focus Mode now — close it again with <kbd>Esc</kbd>.</p>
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
