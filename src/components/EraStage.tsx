import type { Era } from '../data/eras';

function lootLabel(loot: number) {
  if (loot >= 1.7) return 'Mythic odds';
  if (loot >= 1.4) return 'Generous';
  if (loot >= 1.2) return 'Balanced+';
  return 'Classic';
}

/* Authentic island landmarks for each chapter. Kept in one place so the
   cards show real drop spots instead of placeholder names. */
const C1_POIS = ['Tilted Towers', 'Pleasant Park', 'Retail Row', 'Loot Lake', 'Salty Springs'];
const C1_EARLY_POIS = ['Pleasant Park', 'Retail Row', 'Loot Lake', 'Salty Springs', 'Wailing Woods'];
const C2_POIS = ['Lazy Lake', 'Sweaty Sands', 'Misty Meadows', 'Retail Row', 'Salty Springs'];

const PIN_SLOTS = [
  { x: 49, y: 50, main: true },
  { x: 29, y: 33, main: false },
  { x: 70, y: 35, main: false },
  { x: 32, y: 69, main: false },
  { x: 67, y: 66, main: false },
];

function poiNames(era: Era) {
  if (era.chapter === 2) return C2_POIS;
  return era.id <= 1 ? C1_EARLY_POIS : C1_POIS;
}

export default function EraStage({ era }: { era: Era }) {
  const names = poiNames(era);
  const pins = names.map((name, i) => ({ name, ...PIN_SLOTS[i] }));
  const stormX = 50 + Math.cos(era.id * 1.8) * 13;
  const stormY = 50 + Math.sin(era.id * 1.8) * 10;

  return (
    <div
      className="era-stage"
      style={{
        background: `linear-gradient(145deg, ${era.bg} 0%, #090c0b 92%)`,
      }}
    >
      <img
        className="era-stage-mapimg"
        src={`./maps/era-${era.id}.jpg`}
        alt={`${era.label} island map`}
        loading="lazy"
        decoding="async"
      />
      <div className="era-stage-shade" aria-hidden="true" />
      <div className="era-stage-scan" aria-hidden="true" />

      <div className="era-stage-top">
        <span><i className="live-dot" style={{ background: era.accent }} /> Live island map</span>
        <span>{era.label} · {era.build}</span>
      </div>

      <div className="era-stage-map" aria-hidden="true">
        <svg viewBox="0 0 100 100" preserveAspectRatio="none">
          <circle cx={stormX} cy={stormY} r="27" fill="#b078ff" fillOpacity="0.1" stroke="#e3b4ff" strokeOpacity="0.8" strokeWidth="0.45" />
          <circle cx={stormX} cy={stormY} r="16" fill="none" stroke={era.accent2} strokeOpacity="0.8" strokeWidth="0.4" strokeDasharray="1.8 2" />
          <circle cx="50" cy="50" r="33" fill="none" stroke="#ffffff" strokeOpacity="0.28" strokeWidth="0.28" strokeDasharray="1.4 2.2" />
          <path d={`M 50 50 L ${stormX} ${stormY}`} fill="none" stroke="#ffffff" strokeOpacity="0.4" strokeWidth="0.28" strokeDasharray="1.2 1.8" />
        </svg>

        {pins.map((pin, i) => (
          <div
            key={pin.name}
            className={`poi-pin ${pin.main ? 'main' : ''}`}
            style={{
              left: `${pin.x}%`,
              top: `${pin.y}%`,
              ['--pin-accent' as string]: i % 2 === 0 ? era.accent : era.accent2,
            }}
          >
            <span className="poi-dot">{String(i + 1).padStart(2, '0')}</span>
            <span className="poi-name">{pin.name}</span>
          </div>
        ))}
      </div>

      <div className="era-stage-code" aria-hidden="true">{era.code}</div>

      <div className="era-stage-bottom">
        <span className="stage-chip">Loot · {lootLabel(era.loot)}</span>
        <span className="stage-chip">Storm ×{era.storm.toFixed(2)}</span>
        <span className="stage-chip">{era.bots} players</span>
        <span className="stage-chip">Perk · {era.perk.name}</span>
      </div>
    </div>
  );
}
