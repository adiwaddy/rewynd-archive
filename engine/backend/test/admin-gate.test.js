import assert from "node:assert/strict";
import { once } from "node:events";
import test from "node:test";
import express from "express";
import { panelGate } from "../src/admin/dev-gate.js";

async function gatedBackend(t) {
  const reached = [];
  const app = express();
  app.use("/admin", panelGate());
  for (const route of ["overview", "sessions", "accounts"]) {
    app.get(`/admin/api/${route}`, (req, res) => {
      reached.push(`GET ${route}`);
      res.json({ route });
    });
  }
  app.post("/admin/api/overview", (req, res) => {
    reached.push("POST overview");
    res.json({ route: "overview-write" });
  });
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(async () => {
    await new Promise((resolve) => server.close(resolve));
  });
  return { reached, server };
}

async function request(server, path, headers = {}, method = "GET") {
  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}${path}`, { method, headers });
  const text = await response.text();
  return { status: response.status, text };
}

test("local no-Origin evidence reads pass the admin gate without exposing other admin routes", async (t) => {
  const { reached, server } = await gatedBackend(t);

  const overview = await request(server, "/admin/api/overview");
  assert.equal(overview.status, 200);
  assert.deepEqual(JSON.parse(overview.text), { route: "overview" });

  const sessions = await request(server, "/admin/api/sessions");
  assert.equal(sessions.status, 200);
  assert.deepEqual(JSON.parse(sessions.text), { route: "sessions" });

  const accounts = await request(server, "/admin/api/accounts");
  assert.equal(accounts.status, 404, "unrelated admin APIs remain behind panel authentication");
  assert.equal(accounts.text, "");

  assert.deepEqual(reached, ["GET overview", "GET sessions"]);
});

test("browser-origin and write requests cannot use the local evidence-read exemption", async (t) => {
  const { reached, server } = await gatedBackend(t);

  for (const path of ["/admin/api/overview", "/admin/api/sessions"]) {
    const response = await request(server, path, { Origin: "https://example.invalid" });
    assert.equal(response.status, 404);
    assert.equal(response.text, "");
  }

  const write = await request(server, "/admin/api/overview", {}, "POST");
  assert.equal(write.status, 404);
  assert.deepEqual(reached, [], "gated requests never reach the admin handlers");
});
