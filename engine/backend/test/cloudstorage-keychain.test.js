import assert from "node:assert/strict";
import { once } from "node:events";
import express from "express";
import test from "node:test";
import { dedicatedServerClient } from "../src/accounts/clients.js";
import { requestBuild } from "../src/builds/context.js";
import { cloudStorageRoutes } from "../src/services/arena/cloudstorage.js";
import { keychain } from "../src/services/arena/storefront.js";

test("authenticated 14.60 clients receive the hotfixed pak encryption keys", async (t) => {
  const app = express();
  app.use(requestBuild);
  app.use(cloudStorageRoutes({
    tokens: {
      find: (token) => {
        if (token === "client-token") return {
          token,
          accountId: "player",
          clientId: "fortnite-client",
        };
        if (token === "server-token") return {
          token,
          clientId: dedicatedServerClient.id,
          grantType: "client_credentials",
        };
        return null;
      },
    },
    accounts: { get: () => null },
    network: { reachableAddress: () => "127.0.0.1" },
    settings: { get: () => ({ serverRegions: [] }) },
    friends: { accepted: () => [] },
  }));
  const server = app.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(() => server.close());

  const { port } = server.address();
  const response = await fetch(`http://127.0.0.1:${port}/fortnite/api/cloudstorage/system/DefaultGame.ini`, {
    headers: {
      authorization: "Bearer client-token",
      "user-agent": "Fortnite/++Fortnite+Release-14.60-CL-14786821",
    },
  });
  assert.equal(response.status, 200);
  const ini = await response.text();
  assert.ok(keychain.length > 0);
  const expectedSection = [
    "[HotfixedEncryptionKeys]",
    ...keychain.map((entry) => `+Keys="${entry.replace(":", ",")}"`),
    "",
  ].join("\r\n");
  assert.ok(ini.includes(expectedSection));

  const serverResponse = await fetch(`http://127.0.0.1:${port}/fortnite/api/cloudstorage/system/DefaultGame.ini`, {
    headers: {
      authorization: "Bearer server-token",
      "user-agent": "Fortnite/++Fortnite+Release-14.60-CL-14786821",
    },
  });
  assert.equal(serverResponse.status, 200);
  const serverIni = await serverResponse.text();
  assert.ok(serverIni.includes(expectedSection));
});
