import assert from "node:assert/strict";
import { once } from "node:events";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import express from "express";
import { adminRoutes } from "../src/admin/routes.js";
import { createSettingsStore } from "../src/settings/store.js";

async function backend(t) {
  const dataDir = mkdtempSync(path.join(tmpdir(), "rewynd-launcher-events-test-"));
  const settings = createSettingsStore(dataDir);
  const app = express();
  app.use(express.json());
  app.use(adminRoutes({
    settings,
    accounts: { list: () => [] },
    profiles: {},
    sessions: { list: () => [] },
  }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(async () => {
    await new Promise((resolve) => server.close(resolve));
    rmSync(dataDir, { recursive: true, force: true });
  });
  return { settings, server, dataDir };
}

async function restartBackend(t, dataDir, previousServer) {
  await new Promise((resolve) => previousServer.close(resolve));
  const settings = createSettingsStore(dataDir);
  const app = express();
  app.use(express.json());
  app.use(adminRoutes({
    settings,
    accounts: { list: () => [] },
    profiles: {},
    sessions: { list: () => [] },
  }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(async () => {
    await new Promise((resolve) => server.close(resolve));
  });
  return { settings, server };
}

async function adminRequest(server, pathName, body) {
  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}${pathName}`, {
    method: body ? "POST" : "GET",
    headers: body ? { "content-type": "application/json" } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  return { status: response.status, body: await response.json() };
}

async function request(server, build, body) {
  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}/admin/api/launcher/events${body ? "" : `?build=${build}`}`, {
    method: body ? "POST" : "GET",
    headers: body ? { "content-type": "application/json" } : undefined,
    body: body ? JSON.stringify({ build, ...body }) : undefined,
  });
  return { status: response.status, body: await response.json() };
}

function event(body, id) {
  return body.events.find((entry) => entry.id === id);
}

function ltm(body, id) {
  return body.ltms.list.find((entry) => entry.id === id);
}

test("launcher events expose The Device and Galactus only on their real builds with schedule controls", async (t) => {
  const { settings, server } = await backend(t);

  const device = await request(server, 13498980);
  assert.equal(device.status, 200);
  assert.equal(device.body.build, 13498980);
  assert.ok(event(device.body, "theDevice1261"));
  assert.equal(event(device.body, "theDevice1261").name, "The Device (live event)");
  assert.deepEqual([...event(device.body, "theDevice1261").modes].sort(), ["custom", "dates", "off"]);
  assert.equal(event(device.body, "theDevice1261").now, true);
  assert.equal(event(device.body, "galactusEvent1460"), undefined);
  assert.equal(ltm(device.body, "theDevice").playlistId, 323);
  assert.equal(ltm(device.body, "theDevice").playlistName, "Playlist_Fritter_40");
  assert.equal(ltm(device.body, "theDevice").eventOnly, true);
  assert.equal(ltm(device.body, "theDevice").canSet, false);

  const deviceLobby = await request(server, 13315662);
  assert.equal(deviceLobby.status, 200);
  assert.equal(deviceLobby.body.build, 13315662);
  assert.equal(event(deviceLobby.body, "theDevice1261"), undefined);
  assert.equal(ltm(deviceLobby.body, "theDevice"), undefined);
  const lobbySettingsBefore = settings.get().events;
  const unsupportedLobbyWrite = await request(server, 13315662, { event: "theDevice1261", mode: "dates" });
  assert.equal(unsupportedLobbyWrite.status, 400);
  assert.deepEqual(settings.get().events, lobbySettingsBefore);

  const eventSettingsBefore = settings.get().events;
  const wrongDeviceBuild = await request(server, 14786821, { event: "theDevice1261", mode: "dates" });
  assert.equal(wrongDeviceBuild.status, 400);
  assert.equal(wrongDeviceBuild.body.errorCode, "errors.com.rewyndinc.common.invalid_parameter");
  assert.deepEqual(settings.get().events, eventSettingsBefore);

  const deviceModeBefore = settings.get().matchmakingModes.theDevice;
  const deviceToggle = await request(server, 13498980, { ltm: { id: "theDevice", enabled: true } });
  assert.equal(deviceToggle.status, 400);
  assert.equal(settings.get().matchmakingModes.theDevice, deviceModeBefore);

  const galactus = await request(server, 14786821);
  assert.equal(galactus.status, 200);
  assert.equal(galactus.body.build, 14786821);
  assert.equal(event(galactus.body, "theDevice1261"), undefined);
  assert.equal(event(galactus.body, "galactusEvent1460").name, "The Devourer of Worlds (live event)");
  assert.deepEqual([...event(galactus.body, "galactusEvent1460").modes].sort(), ["custom", "dates", "off"]);
  assert.equal(event(galactus.body, "galactusEvent1460").now, true);
  assert.equal(ltm(galactus.body, "galactusEvent").playlistId, 322);
  assert.equal(ltm(galactus.body, "galactusEvent").playlistName, "Playlist_Junior_32");
  assert.equal(ltm(galactus.body, "galactusEvent").eventOnly, true);
  assert.equal(ltm(galactus.body, "galactusEvent").canSet, false);

  const galactusSettingsBefore = settings.get().events;
  const wrongGalactusBuild = await request(server, 13498980, { event: "galactusEvent1460", mode: "dates" });
  assert.equal(wrongGalactusBuild.status, 400);
  assert.equal(wrongGalactusBuild.body.errorCode, "errors.com.rewyndinc.common.invalid_parameter");
  assert.deepEqual(settings.get().events, galactusSettingsBefore);

  const galactusModeBefore = settings.get().matchmakingModes.galactusEvent;
  const galactusToggle = await request(server, 14786821, { ltm: { id: "galactusEvent", enabled: true } });
  assert.equal(galactusToggle.status, 400);
  assert.equal(settings.get().matchmakingModes.galactusEvent, galactusModeBefore);

  const started = await request(server, 14786821, { event: "galactusEvent1460", mode: "now" });
  assert.equal(started.status, 200);
  assert.equal(event(started.body, "galactusEvent1460").mode, "custom");
  assert.ok(Date.parse(event(started.body, "galactusEvent1460").startAt) > Date.now());
});

test("launcher events expose and set Infinity Gauntlet on 4.1 and 4.2, never as a 14.60 mode", async (t) => {
  const { settings, server } = await backend(t);
  settings.update({ ltmOriginalDates: false, allGameModes: false });

  for (const build of [4053532, 4072250]) {
    const response = await request(server, build);
    assert.equal(response.status, 200);
    assert.ok(ltm(response.body, "infinityGauntlet"));
    assert.equal(ltm(response.body, "infinityGauntlet").name, "Infinity Gauntlet");
    assert.equal(ltm(response.body, "infinityGauntlet").playlistId, 33);
    assert.equal(ltm(response.body, "infinityGauntlet").playlistName, "Playlist_Carmine");
    assert.match(ltm(response.body, "infinityGauntlet").description, /Thanos/);
    assert.equal(ltm(response.body, "infinityGauntlet").canSet, build === 4072250);
    assert.equal(ltm(response.body, "infinityGauntlet").enabled, build === 4053532);
  }

  for (const build of [4039451, 4166199]) {
    const response = await request(server, build);
    assert.equal(response.status, 200);
    assert.equal(ltm(response.body, "infinityGauntlet"), undefined);
  }

  const latest = await request(server, 14786821);
  assert.equal(ltm(latest.body, "infinityGauntlet"), undefined);

  const malformed = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: "true" } });
  assert.equal(malformed.status, 400);
  assert.equal(settings.get().matchmakingModes.infinityGauntlet, false);

  const enabled = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: true } });
  assert.equal(enabled.status, 200);
  assert.equal(ltm(enabled.body, "infinityGauntlet").enabled, true);

  const disabled = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: false } });
  assert.equal(disabled.status, 200);
  assert.equal(ltm(disabled.body, "infinityGauntlet").enabled, false);

  const compatibleBuild = await request(server, 4053532);
  assert.equal(compatibleBuild.status, 200);
  assert.equal(ltm(compatibleBuild.body, "infinityGauntlet").enabled, true);
  assert.equal(ltm(compatibleBuild.body, "infinityGauntlet").canSet, false);

  const firstBuildWrite = await request(server, 4053532, { ltm: { id: "infinityGauntlet", enabled: false } });
  assert.equal(firstBuildWrite.status, 400);
  assert.equal(settings.get().matchmakingModes.infinityGauntlet, false);

  const wrongBuild = await request(server, 14786821, { ltm: { id: "infinityGauntlet", enabled: true } });
  assert.equal(wrongBuild.status, 400);
  assert.equal(wrongBuild.body.errorCode, "errors.com.rewyndinc.common.invalid_parameter");
  assert.equal(wrongBuild.body.ltms, undefined);
});

test("launcher LTM writes fail closed when manual switches cannot take effect", async (t) => {
  const { settings, server } = await backend(t);

  settings.update({ ltmOriginalDates: true });
  const originalDates = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: true } });
  assert.equal(originalDates.status, 400);
  assert.equal(settings.get().matchmakingModes.infinityGauntlet, false);
  assert.equal(originalDates.body.ltms, undefined);

  settings.update({ ltmOriginalDates: false, allGameModes: true });
  const allModes = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: false } });
  assert.equal(allModes.status, 400);
  assert.equal(settings.get().matchmakingModes.infinityGauntlet, false);
  assert.equal(allModes.body.ltms, undefined);
});

test("launcher event and LTM writes stay in sync with the admin API and a settings restart", async (t) => {
  const { settings, server, dataDir } = await backend(t);

  for (const options of [{ originalDates: "false" }, {}, { other: false }, null]) {
    const invalidOptions = await request(server, 4072250, { ltmOptions: options });
    assert.equal(invalidOptions.status, 400);
    assert.equal(settings.get().ltmOriginalDates, true);
    assert.equal(settings.get().allGameModes, true);
  }

  const configured = await request(server, 4072250, { ltmOptions: { originalDates: false, allGameModes: false } });
  assert.equal(configured.status, 200);
  assert.equal(configured.body.ltms.originalDates, false);
  assert.equal(configured.body.ltms.allGameModes, false);

  const manual = await request(server, 4072250);
  assert.equal(ltm(manual.body, "infinityGauntlet").canSet, true);

  const enabled = await request(server, 4072250, { ltm: { id: "infinityGauntlet", enabled: true } });
  assert.equal(enabled.status, 200);
  assert.equal(ltm(enabled.body, "infinityGauntlet").enabled, true);

  const deviceStart = new Date(Date.now() + 15 * 60 * 1000).toISOString();
  const device = await request(server, 13498980, {
    event: "theDevice1261",
    mode: "custom",
    startAt: deviceStart,
  });
  assert.equal(device.status, 200);
  assert.equal(event(device.body, "theDevice1261").mode, "custom");
  assert.equal(event(device.body, "theDevice1261").startAt, deviceStart);

  const galactusStart = new Date(Date.now() + 20 * 60 * 1000).toISOString();
  const galactus = await request(server, 14786821, {
    event: "galactusEvent1460",
    mode: "custom",
    startAt: galactusStart,
  });
  assert.equal(galactus.status, 200);
  assert.equal(event(galactus.body, "galactusEvent1460").mode, "custom");
  assert.equal(event(galactus.body, "galactusEvent1460").startAt, galactusStart);

  const { settings: restartedSettings, server: restartedServer } = await restartBackend(t, dataDir, server);
  assert.equal(restartedSettings.get().ltmOriginalDates, false);
  assert.equal(restartedSettings.get().allGameModes, false);
  assert.equal(restartedSettings.get().matchmakingModes.infinityGauntlet, true);

  const overview = await adminRequest(restartedServer, "/admin/api/matchmaking/overview");
  assert.equal(overview.status, 200);
  assert.equal(overview.body.modes.infinityGauntlet, true);
  assert.equal(overview.body.ltms.originalDates, false);
  assert.equal(overview.body.ltms.allGameModes, false);

  const restartedThanos = await request(restartedServer, 4072250);
  assert.equal(ltm(restartedThanos.body, "infinityGauntlet").enabled, true);
  assert.equal(ltm(restartedThanos.body, "infinityGauntlet").canSet, true);

  const restartedDevice = await request(restartedServer, 13498980);
  assert.equal(event(restartedDevice.body, "theDevice1261").mode, "custom");
  assert.equal(event(restartedDevice.body, "theDevice1261").startAt, deviceStart);

  const restartedGalactus = await request(restartedServer, 14786821);
  assert.equal(event(restartedGalactus.body, "galactusEvent1460").mode, "custom");
  assert.equal(event(restartedGalactus.body, "galactusEvent1460").startAt, galactusStart);

  const allModes = await adminRequest(restartedServer, "/admin/api/matchmaking/config", { allGameModes: true });
  assert.equal(allModes.status, 200);
  const synchronized = await request(restartedServer, 4072250);
  assert.equal(synchronized.body.ltms.allGameModes, true);
  assert.equal(ltm(synchronized.body, "infinityGauntlet").canSet, false);
  assert.equal(ltm(synchronized.body, "infinityGauntlet").enabled, true);
});
