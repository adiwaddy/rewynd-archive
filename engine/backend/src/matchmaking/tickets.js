import crypto from "node:crypto";

const ticketTypes = Object.freeze({
  player: "mms-player",
  session: "mms-session",
});

const matchmakingTicketTtlMs = 5 * 60 * 1000;
const allowedClockSkewMs = 30 * 1000;
const ticketIdPattern = /^[a-f0-9]{32}$/;
const identifierPattern = /^[A-Za-z0-9_-]{1,64}$/;
const matchmakingChecksumFor = (payload, signature) => crypto.createHash("sha1")
  .update(Buffer.from(payload.slice(10, 20) + "Don'tMessWithMMS" + signature.slice(2, 10), "utf16le"))
  .digest()
  .subarray(2, 10)
  .toString("hex")
  .toUpperCase();

const isObject = (value) => value !== null && typeof value === "object" && !Array.isArray(value);
const stringListIsValid = (value) => Array.isArray(value)
  && value.length <= 100
  && value.every((entry) => typeof entry === "string" && entry.length > 0 && entry.length <= 512);
const identifiersAreValid = (value) => stringListIsValid(value)
  && value.every((entry) => identifierPattern.test(entry));

function validTicket(ticket, kind, now, ttlMs) {
  if (!isObject(ticket) || ticket.kind !== kind || !Object.hasOwn(ticketTypes, kind)) return false;
  if (typeof ticket.ticketId !== "string" || !ticketIdPattern.test(ticket.ticketId)) return false;
  if (!Number.isSafeInteger(ticket.issued) || ticket.issued < 0) return false;
  if (ticket.issued > now + allowedClockSkewMs || now - ticket.issued >= ttlMs) return false;

  if (kind === "player") {
    return typeof ticket.accountId === "string"
      && identifierPattern.test(ticket.accountId)
      && identifiersAreValid(ticket.partyPlayerIds)
      && ticket.partyPlayerIds.includes(ticket.accountId)
      && typeof ticket.bucketId === "string"
      && ticket.bucketId.length > 0
      && ticket.bucketId.length <= 512;
  }

  return typeof ticket.sessionId === "string"
    && identifierPattern.test(ticket.sessionId)
    && stringListIsValid(ticket.bucketIds)
    && stringListIsValid(ticket.excludedBucketIds);
}

function createTicketCodec({
  secret = crypto.randomBytes(32),
  now = Date.now,
  ttlMs = matchmakingTicketTtlMs,
} = {}) {
  const signatureFor = (payload) => crypto.createHmac("sha256", secret).update(payload).digest("base64");

  function issue(kind, fields) {
    const ticket = {
      ...fields,
      kind,
      ticketId: crypto.randomUUID().replaceAll("-", ""),
      issued: now(),
    };
    const payload = Buffer.from(JSON.stringify(ticket)).toString("base64");
    return {
      ticket,
      response: {
        serviceUrl: fields.serviceUrl,
        ticketType: ticketTypes[kind],
        payload,
        signature: signatureFor(payload),
      },
    };
  }

  function read(authorization) {
    const [scheme, ticketType, payload, signature, checksum, ...extra] = String(authorization ?? "").split(" ");
    if (scheme !== "Epic-Signed" || !ticketType || !payload || !signature || extra.length > 0) return null;

    const expected = Buffer.from(signatureFor(payload));
    const received = Buffer.from(signature);
    if (expected.length !== received.length || !crypto.timingSafeEqual(expected, received)) return null;
    const expectedChecksum = Buffer.from(matchmakingChecksumFor(payload, signature));
    const receivedChecksum = Buffer.from(checksum ?? "");
    if (checksum !== undefined && (expectedChecksum.length !== receivedChecksum.length
      || !crypto.timingSafeEqual(expectedChecksum, receivedChecksum))) return null;

    try {
      const ticket = JSON.parse(Buffer.from(payload, "base64").toString("utf8"));
      if (ticketTypes[ticket?.kind] !== ticketType) return null;
      const timestamp = now();
      if (!Number.isSafeInteger(timestamp) || timestamp < 0) return null;
      return validTicket(ticket, ticket.kind, timestamp, ttlMs) ? ticket : null;
    } catch {
      return null;
    }
  }

  return { issue, read };
}

export {
  allowedClockSkewMs,
  createTicketCodec,
  matchmakingTicketTtlMs,
  ticketTypes,
};
