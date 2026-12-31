'use strict';

const PAIR_INTENTS = new Set(['connect', 'install', 'play']);
const MAX_DEEP_LINK_LENGTH = 2048;
const SESSION_PATTERN = /^[a-f0-9]{32}$/;
const PROOF_PATTERN = /^[A-Za-z0-9_-]{43}$/;

function parseOrigin(value) {
  if (typeof value !== 'string' || value.length > 200 || value.includes('\\')) return null;
  let url;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.origin !== value || url.username || url.password || url.pathname !== '/' || url.search || url.hash) return null;
  const localDevelopment = url.protocol === 'http:'
    && ['127.0.0.1', 'localhost'].includes(url.hostname)
    && ['4173', '5173'].includes(url.port);
  if (url.protocol !== 'https:' && !localDevelopment) return null;
  return url.origin;
}

function parseProtocolRequest(value) {
  if (typeof value !== 'string' || value.length === 0 || value.length > MAX_DEEP_LINK_LENGTH) return null;
  let url;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== 'rewynd:' || url.host !== 'play' || !['', '/'].includes(url.pathname)) return null;
  const keys = [...url.searchParams.keys()];
  if (keys.length === 0) return { kind: 'open' };
  if (keys.length !== new Set(keys).size || keys.some((key) => !['v', 'session', 'proof', 'origin', 'intent'].includes(key))) return null;
  const session = url.searchParams.get('session') || '';
  const proof = url.searchParams.get('proof') || '';
  const origin = parseOrigin(url.searchParams.get('origin') || '');
  const intent = url.searchParams.get('intent') || 'connect';
  if (url.searchParams.get('v') !== '1' || !SESSION_PATTERN.test(session) || !PROOF_PATTERN.test(proof)) return null;
  if (!origin || !PAIR_INTENTS.has(intent)) return null;
  return { kind: 'pair', session, proof, origin, intent };
}

function browserProtocolUrl({ session, proof, origin, intent = 'connect' }) {
  const params = new URLSearchParams({ v: '1', session, proof, origin, intent });
  return `rewynd://play?${params.toString()}`;
}

module.exports = {
  MAX_DEEP_LINK_LENGTH,
  parseOrigin,
  parseProtocolRequest,
  browserProtocolUrl,
};
