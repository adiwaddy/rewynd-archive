'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');

const MAX_SESSIONS = 32;
const PAIR_WINDOW_MS = 10 * 60 * 1000;
const SESSION_TTL_MS = 30 * 24 * 60 * 60 * 1000;

function randomToken() {
  return crypto.randomBytes(32).toString('base64url');
}

function digest(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

function sameDigest(left, right) {
  if (typeof left !== 'string' || typeof right !== 'string' || !/^[a-f0-9]{64}$/.test(left) || !/^[a-f0-9]{64}$/.test(right)) return false;
  return crypto.timingSafeEqual(Buffer.from(left, 'hex'), Buffer.from(right, 'hex'));
}

class SessionStore {
  constructor({ stateDir, now = () => Date.now() }) {
    this.stateDir = path.resolve(stateDir);
    this.filePath = path.join(this.stateDir, 'sessions.json');
    this.now = now;
    this.sessions = new Map();
    this.load();
  }

  load() {
    let parsed;
    try {
      parsed = JSON.parse(fs.readFileSync(this.filePath, 'utf8'));
    } catch (error) {
      if (error.code !== 'ENOENT') this.sessions.clear();
      return;
    }
    if (parsed?.version !== 1 || !parsed.sessions || typeof parsed.sessions !== 'object' || Array.isArray(parsed.sessions)) return;
    for (const [id, record] of Object.entries(parsed.sessions)) {
      if (!/^[a-f0-9]{32}$/.test(id) || !record || typeof record.origin !== 'string' || typeof record.token !== 'string' || typeof record.csrf !== 'string') continue;
      this.sessions.set(id, { ...record, id });
    }
    this.prune();
  }

  save() {
    fs.mkdirSync(this.stateDir, { recursive: true, mode: 0o700 });
    try { fs.chmodSync(this.stateDir, 0o700); } catch { /* Windows ACLs differ. */ }
    const sessions = Object.fromEntries(this.sessions.entries());
    const temporary = `${this.filePath}.${process.pid}.${crypto.randomBytes(6).toString('hex')}.tmp`;
    fs.writeFileSync(temporary, `${JSON.stringify({ version: 1, sessions }, null, 2)}\n`, { mode: 0o600, flag: 'wx' });
    try { fs.chmodSync(temporary, 0o600); } catch { /* Windows ACLs differ. */ }
    fs.renameSync(temporary, this.filePath);
  }

  prune() {
    const now = this.now();
    for (const [id, session] of this.sessions) {
      const lastSeen = Number(session.lastSeenAt || session.createdAt || 0);
      if (!lastSeen || now - lastSeen > SESSION_TTL_MS) this.sessions.delete(id);
    }
    if (this.sessions.size <= MAX_SESSIONS) return;
    const oldest = [...this.sessions.values()]
      .sort((a, b) => Number(a.lastSeenAt || a.createdAt) - Number(b.lastSeenAt || b.createdAt));
    while (this.sessions.size > MAX_SESSIONS) this.sessions.delete(oldest.shift().id);
  }

  beginPair({ session, proof, origin, intent }) {
    this.prune();
    const existing = this.sessions.get(session);
    if (existing && existing.origin === origin && sameDigest(existing.proofHash, digest(proof))) return { ...existing };
    const now = this.now();
    const record = {
      id: session,
      origin,
      intent,
      proofHash: digest(proof),
      token: randomToken(),
      csrf: randomToken(),
      status: 'pending',
      createdAt: now,
      approvedAt: 0,
      lastSeenAt: now,
    };
    this.sessions.set(session, record);
    while (this.sessions.size > MAX_SESSIONS) this.sessions.delete(this.sessions.keys().next().value);
    this.save();
    return { ...record };
  }

  settlePair(session, approved) {
    const record = this.sessions.get(session);
    if (!record || record.status !== 'pending') return record ? { ...record } : null;
    record.status = approved ? 'ready' : 'denied';
    record.approvedAt = this.now();
    this.save();
    return { ...record };
  }

  completePair(session, proof) {
    const record = this.sessions.get(session);
    if (!record || !sameDigest(record.proofHash, digest(proof))) return null;
    if (this.now() - Number(record.createdAt) > PAIR_WINDOW_MS) return { expired: true };
    if (record.status === 'ready') {
      return { token: record.token, csrfToken: record.csrf };
    }
    return { status: record.status };
  }

  authenticate(token) {
    if (typeof token !== 'string' || token.length !== 43) return null;
    const tokenHash = digest(token);
    const now = this.now();
    for (const record of this.sessions.values()) {
      if (record.status !== 'ready' || !sameDigest(digest(record.token), tokenHash)) continue;
      if (now - Number(record.lastSeenAt) > SESSION_TTL_MS) return null;
      return record;
    }
    return null;
  }

  touch(record) {
    const stored = this.sessions.get(record.id);
    if (!stored) return;
    stored.lastSeenAt = this.now();
    // Avoid a disk write on every poll. A restart still leaves ample session time.
    if (!stored.savedSeenAt || stored.lastSeenAt - stored.savedSeenAt > 60 * 60 * 1000) {
      stored.savedSeenAt = stored.lastSeenAt;
      this.save();
    }
  }

  authorize(record, csrfToken) {
    const stored = this.sessions.get(record.id);
    return stored && stored.status === 'ready' && sameDigest(digest(stored.csrf), digest(csrfToken));
  }

  revoke(id) {
    const removed = this.sessions.delete(id);
    if (removed) this.save();
    return removed;
  }
}

module.exports = {
  MAX_SESSIONS,
  PAIR_WINDOW_MS,
  SESSION_TTL_MS,
  SessionStore,
  digest,
};
