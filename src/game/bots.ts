/* ------------------------------------------------------------------ */
/*  Rival skill tiers                                                  */
/*  Every lobby has a mix of levels. Higher tiers react faster, hit    */
/*  harder, carry shields, build cover and push; lower tiers miss,     */
/*  wander and give you room to breathe.                               */
/* ------------------------------------------------------------------ */

export type BotTierKey = 'rookie' | 'regular' | 'veteran' | 'elite' | 'champion';

export interface BotTier {
  key: BotTierKey;
  name: string;
  color: string;
  /** Chance to land a shot at mid range (before distance falloff). */
  accuracy: number;
  /** Seconds between AI decisions. */
  reaction: number;
  /** Base seconds between shots. */
  fireGap: number;
  /** Base damage per hit. */
  damage: number;
  /** Movement speed multiplier. */
  speed: number;
  /** Engagement range in metres. */
  range: number;
  /** Starting shield. */
  shield: number;
  /** Preferred distance from a target. */
  preferredRange: number;
  /** Chance to throw up a wall when hit. */
  buildChance: number;
  /** Health regenerated per second after 4s out of combat. */
  regen: number;
  /** Relative weight at era 0. */
  weight: number;
}

export const BOT_TIERS: BotTier[] = [
  {
    key: 'rookie', name: 'Rookie', color: '#9fb2c4',
    accuracy: 0.2, reaction: 0.72, fireGap: 1.62, damage: 6, speed: 0.86, range: 17,
    shield: 0, preferredRange: 6, buildChance: 0, regen: 0, weight: 34,
  },
  {
    key: 'regular', name: 'Regular', color: '#6fd6a1',
    accuracy: 0.33, reaction: 0.5, fireGap: 1.24, damage: 8, speed: 0.96, range: 21,
    shield: 15, preferredRange: 8, buildChance: 0.06, regen: 0, weight: 30,
  },
  {
    key: 'veteran', name: 'Veteran', color: '#5db8ff',
    accuracy: 0.45, reaction: 0.36, fireGap: 0.95, damage: 10, speed: 1.05, range: 25,
    shield: 30, preferredRange: 10, buildChance: 0.2, regen: 2, weight: 21,
  },
  {
    key: 'elite', name: 'Elite', color: '#c084ff',
    accuracy: 0.58, reaction: 0.25, fireGap: 0.7, damage: 12, speed: 1.15, range: 30,
    shield: 50, preferredRange: 12, buildChance: 0.4, regen: 4, weight: 10,
  },
  {
    key: 'champion', name: 'Champion', color: '#ffce52',
    accuracy: 0.72, reaction: 0.16, fireGap: 0.5, damage: 14, speed: 1.26, range: 35,
    shield: 75, preferredRange: 14, buildChance: 0.62, regen: 6, weight: 5,
  },
];

export function tierWeight(tier: BotTier, eraId: number): number {
  const t = Math.max(0, Math.min(14, eraId)) / 14;
  switch (tier.key) {
    case 'rookie': return Math.max(4, tier.weight - t * 28);
    case 'regular': return tier.weight - t * 8;
    case 'veteran': return tier.weight + t * 6;
    case 'elite': return tier.weight + t * 17;
    case 'champion': return tier.weight + t * 12;
  }
}

/** Pick a mixed-skill rival, scaling the lobby gently with the era. */
export function rollBotTier(rng: () => number, eraId: number, index = 0, total = 1): BotTier {
  // Every sizeable lobby guarantees a rookie and a champion so the skill
  // range is always visible and the fights feel varied.
  if (total >= 6) {
    if (index === 0) return BOT_TIERS[0];
    if (index === total - 1) return BOT_TIERS[BOT_TIERS.length - 1];
  }
  const weights = BOT_TIERS.map((tier) => tierWeight(tier, eraId));
  const sum = weights.reduce((a, b) => a + b, 0);
  let roll = rng() * sum;
  for (let i = 0; i < BOT_TIERS.length; i++) {
    roll -= weights[i];
    if (roll <= 0) return BOT_TIERS[i];
  }
  return BOT_TIERS[1];
}

export function tierByName(name: string): BotTier | undefined {
  return BOT_TIERS.find((tier) => tier.name.toLowerCase() === name.toLowerCase());
}
