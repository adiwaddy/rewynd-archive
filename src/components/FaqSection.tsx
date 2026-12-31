import { ArrowUpRight, ChevronDown, Focus } from 'lucide-react';

const FAQS = [
  {
    q: 'Is Rewynd really free?',
    a: 'Yes. Local Engine control, explicit CloudPlay fallback and launcher builds are free to open. There are no ads or paid tiers on the website.',
  },
  {
    q: 'What does Chrome local play run?',
    a: 'Chrome pairs with Rewynd Launcher and opens the actual Rewynd Engine on your Mac or PC; the game does not run as browser JavaScript. Devices that cannot run it can explicitly start the same real Engine on a remote GPU. There is no browser arena or silent substitute.',
  },
  {
    q: 'How does season setup work?',
    a: 'From Home, open Season and select a packaged build: era 12 (12.61 / CL-13498980) or era 14 (14.60 / CL-14786821). Download that full season, then use Play or open Locker. Other eras are Reference only · Not packaged with no full-season download; exact installed builds can still open locally.',
  },
  {
    q: 'Which modes and live events are offered?',
    a: 'Only features exposed by the selected real Engine build. Battle Royale, Arena and tournaments follow its capability report. Best-of-season events such as Thanos are curated only when the exact build and playlist support them; the website does not substitute a lightweight mode.',
  },
  {
    q: 'Do I need a gaming PC for local play?',
    a: 'You need a supported macOS or Windows device capable of running the real client. Apple silicon Macs use Wine/DXMT and Rosetta; Windows runs the client directly. Other devices can use the real GPU-stream fallback when a runner is available.',
  },
  {
    q: 'What exactly does Focus Mode do?',
    a: 'Press the backtick key (`) to replace the site with a full-page study note on memory and place. Press ` or Esc to return. Focus Mode is a study view, not a cloud-session controller; end the CloudPlay session separately when you finish.',
  },
  {
    q: 'Will it work on a restrictive school network?',
    a: 'Maybe, but no website can guarantee that. The website must first be reachable; local play also needs Rewynd Launcher and loopback permission. Once required season data is present, the Engine can work without the cloud service. GPU streaming additionally needs Supabase plus reachable signaling and WebRTC/TURN endpoints. Nothing here circumvents network policy.',
  },
  {
    q: 'Does the optional Study workspace work offline?',
    a: 'Choose Study in the public site navigation; there is no unlock step. The opened app shell and notes can be cached for offline use, subject to browser policy. After Engine setup and required season data are present, local play and its career/locker files stay on your device. A GPU-stream session always requires a connection.',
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
        <span className="kicker lime">04 / Good questions</span>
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
