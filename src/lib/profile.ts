export interface EraRecord {
  drops: number;
  wins: number;
  kills: number;
  bestPlacement: number;
}

export interface Profile {
  callsign: string;
  drops: number;
  wins: number;
  kills: number;
  damage: number;
  points: number;
  era: Record<string, EraRecord>;
  outfit: number;
  sound: boolean;
  camoOnBlur: boolean;
}

const KEY = 'rewynd.profile.v2';

export const DEFAULT_PROFILE: Profile = {
  callsign: 'Drifter-01',
  drops: 0,
  wins: 0,
  kills: 0,
  damage: 0,
  points: 0,
  era: {},
  outfit: 0,
  sound: true,
  camoOnBlur: true,
};

export function loadProfile(): Profile {
  try {
    const raw = localStorage.getItem(KEY);
    if (!raw) return { ...DEFAULT_PROFILE };
    const parsed = JSON.parse(raw) as Partial<Profile>;
    return { ...DEFAULT_PROFILE, ...parsed, era: parsed.era ?? {} };
  } catch {
    return { ...DEFAULT_PROFILE };
  }
}

export function saveProfile(profile: Profile) {
  try {
    localStorage.setItem(KEY, JSON.stringify(profile));
  } catch {
    /* private mode — keep playing */
  }
  window.dispatchEvent(new CustomEvent('rewynd:profile', { detail: profile }));
}

export interface MatchResult {
  eraId: number;
  placement: number;
  kills: number;
  damage: number;
  won: boolean;
}

export function recordMatch(result: MatchResult): { profile: Profile; earned: number } {
  const profile = loadProfile();
  profile.drops += 1;
  profile.wins += result.won ? 1 : 0;
  profile.kills += result.kills;
  profile.damage += Math.round(result.damage);
  const key = String(result.eraId);
  const rec = profile.era[key] ?? { drops: 0, wins: 0, kills: 0, bestPlacement: 99 };
  rec.drops += 1;
  rec.wins += result.won ? 1 : 0;
  rec.kills += result.kills;
  rec.bestPlacement = Math.min(rec.bestPlacement, result.placement);
  profile.era[key] = rec;
  const earned = (result.won ? 500 : 60) + result.kills * 45 + (25 - Math.min(24, result.placement)) * 8;
  profile.points += earned;
  saveProfile(profile);
  return { profile, earned };
}

export function rankFor(wins: number): { title: string; next: string; progress: number } {
  const ranks = [
    { w: 0, title: 'Fresh Drop' },
    { w: 1, title: 'Island Drifter' },
    { w: 3, title: 'Storm Chaser' },
    { w: 6, title: 'Era Keeper' },
    { w: 10, title: 'Rewynd Legend' },
  ];
  let current = ranks[0];
  let next = ranks[1];
  for (let i = 0; i < ranks.length; i++) {
    if (wins >= ranks[i].w) {
      current = ranks[i];
      next = ranks[i + 1] ?? ranks[i];
    }
  }
  const span = Math.max(1, next.w - current.w);
  const progress = next.w === current.w ? 1 : Math.min(1, (wins - current.w) / span);
  return { title: current.title, next: next.w === current.w ? 'Max rank' : `${next.w - wins} wins to ${next.title}`, progress };
}

export function formatNumber(n: number): string {
  return n.toLocaleString('en-US');
}

export function eraStars(profile: Profile, eraId: number): number {
  const rec = profile.era[String(eraId)];
  if (!rec) return 0;
  if (rec.wins > 0) return 3;
  if (rec.bestPlacement <= 5) return 2;
  return 1;
}
