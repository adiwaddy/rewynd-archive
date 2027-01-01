import assert from "node:assert/strict";
import crypto from "node:crypto";
import test from "node:test";
import {
  allowedClockSkewMs,
  createTicketCodec,
  matchmakingTicketTtlMs,
} from "../src/matchmaking/tickets.js";
import { createMatchmaker } from "../src/matchmaking/service.js";

function playerFields() {
  return {
    accountId: "player-1",
    partyPlayerIds: ["player-1"],
    bucketId: "bucket:NA:Playlist_DefaultSolo",
    build: 3724489,
    serviceUrl: "ws://127.0.0.1:5595",
  };
}

function sessionFields() {
  return {
    sessionId: "session-1",
    accountId: "server-1",
    bucketIds: ["bucket:NA:Playlist_DefaultSolo"],
    excludedBucketIds: [],
    backfill: false,
    maxPlayers: 100,
    build: "3724489",
    serviceUrl: "ws://127.0.0.1:5595",
  };
}

function authorization(response) {
  return `Epic-Signed ${response.ticketType} ${response.payload} ${response.signature}`;
}

function matchmakingChecksum({ payload, signature }) {
  return crypto.createHash("sha1")
    .update(Buffer.from(payload.slice(10, 20) + "Don'tMessWithMMS" + signature.slice(2, 10), "utf16le"))
    .digest()
    .subarray(2, 10)
    .toString("hex")
    .toUpperCase();
}

function matchmaker() {
  return createMatchmaker({
    quiet: true,
    sessions: {
      savedMatches: () => [],
      watch: () => () => {},
    },
  });
}

test("matchmaking tickets expire and reject unreasonable or malformed timestamps", () => {
  let now = 1_000_000;
  const codec = createTicketCodec({ now: () => now });
  const { response } = codec.issue("player", playerFields());
  const header = authorization(response);

  assert.equal(codec.read(header).accountId, "player-1");
  now += matchmakingTicketTtlMs - 1;
  assert.equal(codec.read(header).accountId, "player-1");
  now += 1;
  assert.equal(codec.read(header), null);

  const future = createTicketCodec({ now: () => now });
  const futureTicket = future.issue("player", playerFields());
  now -= allowedClockSkewMs + 1;
  assert.equal(future.read(authorization(futureTicket.response)), null);
});

test("signed ticket payloads must have the fields required by their connection kind", () => {
  const codec = createTicketCodec({ secret: Buffer.alloc(32, 7), now: () => 1000 });
  const player = codec.issue("player", playerFields());
  assert.equal(codec.read(authorization(player.response)).ticketId, player.ticket.ticketId);
  const session = codec.issue("session", sessionFields());
  assert.equal(codec.read(authorization(session.response)).sessionId, "session-1");

  const malformed = [
    ["player", { ...playerFields(), accountId: "missing" }],
    ["player", { ...playerFields(), partyPlayerIds: ["another-player"] }],
    ["player", { ...playerFields(), partyPlayerIds: "player-1" }],
    ["player", { ...playerFields(), bucketId: "" }],
    ["session", { ...sessionFields(), bucketIds: [null] }],
    ["session", { ...sessionFields(), sessionId: "bad session" }],
  ];
  for (const [kind, fields] of malformed) {
    const ticket = codec.issue(kind, fields);
    assert.equal(codec.read(authorization(ticket.response)), null);
  }
});

test("bad signatures, kinds and old tickets from another backend process fail closed", () => {
  const first = createTicketCodec({ secret: Buffer.alloc(32, 1), now: () => 1000 });
  const second = createTicketCodec({ secret: Buffer.alloc(32, 2), now: () => 1000 });
  const { response } = first.issue("session", sessionFields());
  const header = authorization(response);

  assert.equal(first.read(header).sessionId, "session-1");
  assert.equal(first.read(`${header} ${matchmakingChecksum(response)}`).sessionId, "session-1");
  assert.equal(second.read(header), null);
  assert.equal(first.read(`${header} trailing`), null);
  const badChecksum = matchmakingChecksum(response).replace(/.$/, (last) => last === "0" ? "1" : "0");
  assert.equal(first.read(`${header} ${badChecksum}`), null);
  assert.equal(first.read(`${header} ${matchmakingChecksum(response)} unexpected`), null);
  assert.equal(first.read(header.replace(response.ticketType, "mms-player")), null);
  assert.equal(first.read(header.replace(/.$/, "x")), null);
});

test("the real matchmaker uses the bounded ticket codec and invalidates tickets after restart", (t) => {
  const first = matchmaker();
  t.after(() => first.closeAll());
  const player = first.playerTicket(playerFields());
  const session = first.sessionTicket(sessionFields());

  assert.equal(first.readTicket(authorization(player.response)).accountId, "player-1");
  assert.equal(first.readTicket(authorization(session.response)).sessionId, "session-1");

  first.closeAll();
  const restarted = matchmaker();
  t.after(() => restarted.closeAll());
  assert.equal(restarted.readTicket(authorization(player.response)), null);
  assert.equal(restarted.readTicket(authorization(session.response)), null);
});
