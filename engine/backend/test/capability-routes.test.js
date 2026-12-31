import assert from "node:assert/strict";
import { once } from "node:events";
import express from "express";
import test from "node:test";
import { coreStatusRoutes } from "../src/services/rewynd/status.js";

test("Rewynd capability routes expose registered and unregistered build truth", async (t) => {
  const app = express();
  app.use(coreStatusRoutes({ settings: { get: () => ({ serverRegions: [] }) } }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(() => server.close());

  const { port } = server.address();
  const origin = `http://127.0.0.1:${port}`;
  const catalogResponse = await fetch(`${origin}/rewynd/api/capabilities`);
  assert.equal(catalogResponse.status, 200);
  const catalog = await catalogResponse.json();
  assert.equal(catalog.latest.lastVersion, "14.60");
  assert.equal(catalog.eras.length, 14);

  const knownResponse = await fetch(`${origin}/rewynd/api/capabilities/CL-3724489`);
  assert.equal(knownResponse.status, 200);
  const known = await knownResponse.json();
  assert.equal(known.build, "3724489");
  assert.equal(known.version, "1.8");
  assert.equal(known.capabilities.partyJoinConfirmation, true);

  const unknownResponse = await fetch(`${origin}/rewynd/api/capabilities/99999999`);
  assert.equal(unknownResponse.status, 200);
  const unknown = await unknownResponse.json();
  assert.equal(unknown.known, false);
  assert.ok(Object.values(unknown.capabilities).every((supported) => supported === false));

  const statusResponse = await fetch(`${origin}/rewynd/api/status`);
  assert.equal(statusResponse.status, 200);
  const status = await statusResponse.json();
  assert.equal(status.name, "Rewynd backend");
  assert.equal(status.latestEra.lastVersion, "14.60");
});
