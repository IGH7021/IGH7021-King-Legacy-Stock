const test = require("node:test");
const assert = require("node:assert/strict");
const http = require("node:http");

process.env.NODE_ENV = "test";
process.env.SUPABASE_DISABLED = "true";

const { server } = require("../server/server");
const listening = new Promise((resolve, reject) => {
  server.once("error", reject);
  server.listen(0, "127.0.0.1", resolve);
});

function request(path, options = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({
      host: "127.0.0.1",
      port: server.address().port,
      path,
      method: options.method || "GET",
      headers: options.headers || {},
    }, response => {
      const chunks = [];
      response.on("data", chunk => chunks.push(chunk));
      response.on("end", () => resolve({
        statusCode: response.statusCode,
        headers: response.headers,
        body: Buffer.concat(chunks).toString("utf8"),
      }));
    });
    req.once("error", reject);
    if (options.body) req.write(options.body);
    req.end();
  });
}

test("malformed percent-encoding returns 400 and the server remains available", async () => {
  await listening;
  const malformed = await request("/%E0%A4%A");
  assert.equal(malformed.statusCode, 400);

  const valid = await request("/api/config");
  assert.equal(valid.statusCode, 200);
});

test("static requests cannot access test files or nested test paths", async () => {
  await listening;
  for (const path of [
    "/test/server-boundary.test.js",
    "/test/nested/../server-boundary.test.js",
    "/%74est%2fserver-boundary.test.js",
  ]) {
    const response = await request(path);
    assert.equal(response.statusCode, 404, `${path} must be denied`);
  }

  const publicAsset = await request("/css/style.css");
  assert.equal(publicAsset.statusCode, 200);
});

test("Android API requests allow Capacitor CORS without granting it to other origins", async () => {
  await listening;
  const preflight = await request("/api/auth/mobile-session", {
    method: "OPTIONS",
    headers: {
      Origin: "https://localhost",
      "Access-Control-Request-Method": "POST",
      "Access-Control-Request-Headers": "authorization,content-type,x-kls-mobile",
    },
  });
  assert.equal(preflight.statusCode, 204);
  assert.equal(preflight.headers["access-control-allow-origin"], "https://localhost");
  assert.equal(preflight.headers["access-control-allow-credentials"], "true");
  assert.match(preflight.headers["access-control-allow-methods"], /\bPOST\b/);
  for (const header of ["authorization", "content-type", "x-kls-mobile"]) {
    assert.ok(preflight.headers["access-control-allow-headers"].toLowerCase().includes(header));
  }

  const apiResponse = await request("/api/config", { headers: { Origin: "https://localhost" } });
  assert.equal(apiResponse.headers["access-control-allow-origin"], "https://localhost");
  assert.equal(apiResponse.headers["access-control-allow-credentials"], "true");

  const untrusted = await request("/api/auth/mobile-session", {
    method: "OPTIONS",
    headers: {
      Origin: "https://untrusted.example",
      "Access-Control-Request-Method": "POST",
    },
  });
  assert.equal(untrusted.headers["access-control-allow-origin"], undefined);
});

test("Android admin OAuth returns a one-time app session code", async () => {
  await listening;
  const originalFetch = global.fetch;
  const envKeys = ["GITHUB_CLIENT_ID", "GITHUB_CLIENT_SECRET", "GITHUB_ADMIN_USERNAME", "GITHUB_OAUTH_STATE_SECRET"];
  const previousEnv = Object.fromEntries(envKeys.map(key => [key, process.env[key]]));
  Object.assign(process.env, {
    GITHUB_CLIENT_ID: "test-client",
    GITHUB_CLIENT_SECRET: "test-secret",
    GITHUB_ADMIN_USERNAME: "test-admin",
    GITHUB_OAUTH_STATE_SECRET: "test-mobile-oauth-state-secret-with-enough-length",
  });
  global.fetch = async url => String(url) === "https://github.com/login/oauth/access_token"
    ? { ok: true, json: async () => ({ access_token: "test-access-token" }) }
    : { ok: true, json: async () => ({ id: 1, login: "test-admin" }) };

  try {
    const start = await request("/api/auth/github?mobile=1");
    assert.equal(start.statusCode, 302);
    const authorizationUrl = new URL(start.headers.location);
    const callback = await request(`/api/auth/github/callback?code=oauth-code&state=${encodeURIComponent(authorizationUrl.searchParams.get("state"))}`);
    assert.equal(callback.statusCode, 302);
    const appLink = new URL(callback.headers.location);
    assert.equal(appLink.protocol, "com.igh7021.kinglegacystock:");
    assert.equal(appLink.searchParams.get("github"), "code");

    const requestOptions = {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ code: appLink.searchParams.get("code") }),
    };
    const exchanged = await request("/api/auth/mobile-session", requestOptions);
    assert.equal(exchanged.statusCode, 200);
    const session = JSON.parse(exchanged.body);
    assert.equal(session.admin, true);
    assert.equal((await request("/api/auth/mobile-session", requestOptions)).statusCode, 401);
    const logout = await request("/api/auth/logout", {
      method: "POST",
      headers: { Authorization: `Bearer ${session.token}` },
    });
    assert.equal(logout.statusCode, 204);
    assert.equal((await request("/api/auth/session", {
      headers: { Authorization: `Bearer ${session.token}` },
    })).statusCode, 401);

    const webStart = await request("/api/auth/github");
    const webAuthorizationUrl = new URL(webStart.headers.location);
    const webCallback = await request(`/api/auth/github/callback?code=oauth-code&state=${encodeURIComponent(webAuthorizationUrl.searchParams.get("state"))}`);
    assert.equal(webCallback.statusCode, 302);
    assert.match(webCallback.headers.location, /\/\?github=success$/);
  } finally {
    global.fetch = originalFetch;
    for (const key of envKeys) {
      if (previousEnv[key] === undefined) delete process.env[key];
      else process.env[key] = previousEnv[key];
    }
  }
});

test.after(async () => {
  if (server.listening) await new Promise(resolve => server.close(resolve));
});
