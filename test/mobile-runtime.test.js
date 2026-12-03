const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "js", "mobile-runtime.js"), "utf8");

function createRuntime(origin) {
  const calls = [];
  const window = {
    fetch: async (...args) => {
      calls.push(args);
      return {};
    },
  };
  vm.runInNewContext(source, {
    window,
    location: { origin, href: `${origin}/` },
    URL,
    Headers,
    Request,
  });
  return { window, calls };
}

test("Android API requests use the production API and include native credentials", async () => {
  const { window, calls } = createRuntime("https://localhost");

  await window.fetch("/api/auth/session", { credentials: "same-origin" });

  assert.equal(calls[0][0], "https://igh7021-kinglegacy-stock.onrender.com/api/auth/session");
  assert.equal(calls[0][1].headers.get("X-KLS-Mobile"), "android");
  assert.equal(calls[0][1].credentials, "include");
  assert.equal(window.mobileApiUrl("/api/auth/github"), "https://igh7021-kinglegacy-stock.onrender.com/api/auth/github");
});

test("non-API resources and ordinary browser requests keep their original URLs", async () => {
  const android = createRuntime("https://localhost");
  await android.window.fetch("/assets/products/item.webp");
  assert.equal(android.calls[0][0], "/assets/products/item.webp");

  const browser = createRuntime("https://example.com");
  await browser.window.fetch("/api/config");
  assert.equal(browser.calls[0][0], "/api/config");
  assert.equal(browser.calls[0][1], undefined);
  assert.equal(browser.window.mobileApiUrl("/api/config"), "/api/config");
});
