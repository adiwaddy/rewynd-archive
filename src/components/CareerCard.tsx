import { RotateCcw, Star, Trophy } from 'lucide-react';
import { ERAS } from '../data/eras';
import { eraStars, formatNumber, rankFor, type Profile } from '../lib/profile';

interface Props {
  profile: Profile;
  onSelectEra: (id: number) => void;
  onReset: () => void;
}

export default function CareerCard({ profile, onSelectEra, onReset }: Props) {
  const rank = rankFor(profile.wins);
  return (
    <article id="career" className="bento-card bento-career">
      <div className="career-intro">
        <span className="kicker">Career · saved in this browser</span>
        <h3>Your legend,<br /><em>kept locally.</em></h3>
        <p>No account. No cloud. Just your drops, wins and era stars — remembered by this device and ready when you are.</p>
        <div className="career-rank">
          <div className="career-rank-top">
            <span><Trophy size={15} /> {rank.title}</span>
            <small>{rank.next}</small>
          </div>
          <div className="career-rank-bar"><span style={{ width: `${Math.round(rank.progress * 100)}%` }} /></div>
          <div className="career-callsign">Callsign <strong>{profile.callsign}</strong></div>
        </div>
        {profile.drops > 0 && (
          <button type="button" className="career-reset" onClick={onReset}>
            <RotateCcw size={13} /> Reset progress
          </button>
        )}
      </div>

      <div className="career-stats">
        <div>
          <span>Drops</span>
          <strong>{formatNumber(profile.drops)}</strong>
        </div>
        <div>
          <span>Wins</span>
          <strong>{formatNumber(profile.wins)}</strong>
        </div>
        <div>
          <span>Eliminations</span>
          <strong>{formatNumber(profile.kills)}</strong>
        </div>
        <div>
          <span>Points</span>
          <strong>{formatNumber(profile.points)}</strong>
        </div>
      </div>

      <div className="career-eras">
        <div className="career-eras-head">
          <span>Era stars</span>
          <span><Star size={12} fill="currentColor" /> win an era for all three</span>
        </div>
        <div className="career-era-grid">
          {ERAS.map((era) => {
            const stars = eraStars(profile, era.id);
            return (
              <button
                key={era.id}
                type="button"
                className={`career-era ${stars > 0 ? 'earned' : ''}`}
                style={{ ['--era-accent' as string]: era.accent }}
                onClick={() => onSelectEra(era.id)}
                title={`${era.label} · ${era.name} — ${stars} of 3 stars`}
              >
                <span>{era.code}</span>
                <div className="career-era-stars">
                  {[0, 1, 2].map((i) => (
                    <i key={i} className={i < stars ? 'on' : ''} />
                  ))}
                </div>
              </button>
            );
          })}
        </div>
      </div>
    </article>
  );
}
