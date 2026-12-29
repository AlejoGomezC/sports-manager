import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const origin = process.env.SPORTS_AUTH_TEST_URL ?? "http://localhost:5174";
const email = process.env.SPORTS_AUTH_TEST_EMAIL ?? "admin@example.test";
const password = readFileSync(
  process.env.SPORTS_AUTH_TEST_PASSWORD_FILE,
  "utf8",
);

function browser() {
  const cookies = new Map();
  return async (path, { body, headers = {}, useCookies = true } = {}) => {
    const response = await fetch(new URL(path, origin), {
      method: body === undefined ? "GET" : "POST",
      headers: {
        ...(body === undefined ? {} : { "Content-Type": "application/json" }),
        ...(useCookies
          ? {
              Cookie: [...cookies]
                .map(([key, value]) => `${key}=${value}`)
                .join("; "),
            }
          : {}),
        ...headers,
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      redirect: "manual",
    });
    for (const header of response.headers.getSetCookie()) {
      const cookie = header.split(";", 1)[0];
      const separator = cookie.indexOf("=");
      cookies.set(cookie.slice(0, separator), cookie.slice(separator + 1));
    }
    return response;
  };
}

async function csrf(client) {
  const response = await client("/api/auth/csrf");
  assert.equal(response.status, 200);
  assert.match(response.headers.get("cache-control"), /no-store/i);
  const { token } = await response.json();
  assert.ok(token);
  return { "X-Sports-CSRF": token };
}

test("administrator authorization, login validation, persistence, and revocable logout", async () => {
  const client = browser();
  assert.equal((await client("/health")).status, 200);
  assert.equal((await client("/health/ready")).status, 200);
  assert.equal((await client("/api/auth/session")).status, 401);
  assert.equal(
    (
      await client("/api/auth/session", {
        headers: { "X-Role": "Administrator", "X-User": email },
      })
    ).status,
    401,
  );
  assert.equal((await client("/api/auth/logout", { body: {} })).status, 401);
  assert.equal((await client("/api/auth/register", { body: {} })).status, 401);

  const credentials = { email, password };
  assert.equal(
    (await client("/api/auth/login", { body: credentials })).status,
    400,
  );
  const headers = await csrf(client);
  assert.equal(
    (
      await client("/api/auth/login", {
        body: credentials,
        headers,
        useCookies: false,
      })
    ).status,
    400,
  );
  const invalid = await client("/api/auth/login", {
    body: { email: "invalid", password },
    headers,
  });
  assert.equal(invalid.status, 400);
  assert.equal(
    (await invalid.json()).title,
    "Enter a valid email and password.",
  );

  const wrongPassword = await client("/api/auth/login", {
    body: { email, password: "not-the-fixture-password" },
    headers,
  });
  const unknownEmail = await client("/api/auth/login", {
    body: { email: "unknown@example.test", password },
    headers,
  });
  assert.equal(wrongPassword.status, 401);
  assert.equal(unknownEmail.status, 401);
  const failed = await wrongPassword.json();
  assert.equal(failed.title, (await unknownEmail.json()).title);
  assert.ok(!JSON.stringify(failed).includes(email));

  const login = await client("/api/auth/login", {
    body: { email: email.toUpperCase(), password },
    headers,
  });
  assert.equal(login.status, 204);
  assert.match(login.headers.get("cache-control"), /no-store/i);
  assert.equal((await client("/api/auth/register", { body: {} })).status, 404);
  const issuedAt = Date.now();
  const cookie = login.headers
    .getSetCookie()
    .find((value) => value.startsWith("SportsManager.Session="));
  assert.match(cookie, /;\s*httponly/i);
  assert.match(cookie, /;\s*samesite=strict/i);
  const expiration = Date.parse(/expires=([^;]+)/i.exec(cookie)[1]);
  assert.ok(Math.abs(expiration - issuedAt - 8 * 60 * 60 * 1000) < 15_000);

  for (let request = 0; request < 2; request += 1) {
    const session = await client("/api/auth/session");
    assert.equal(session.status, 200);
    assert.match(session.headers.get("cache-control"), /no-store/i);
    assert.deepEqual(await session.json(), { email });
  }

  assert.equal(
    (await client("/api/auth/logout", { body: {}, headers })).status,
    400,
    "Anonymous CSRF token must not authorize authenticated logout",
  );
  assert.equal((await client("/api/auth/session")).status, 200);
  assert.equal(
    (
      await client("/api/auth/logout", {
        body: {},
        headers: await csrf(client),
      })
    ).status,
    204,
  );
  assert.equal((await client("/api/auth/session")).status, 401);

  const replay = await browser()("/api/auth/session", {
    headers: { Cookie: cookie.split(";", 1)[0] },
  });
  assert.equal(
    replay.status,
    401,
    "Server must reject a revoked session even with the original cookie",
  );
});

const fixtureDatabase = process.env.SPORTS_AUTH_TEST_DATABASE;

test(
  "a server-expired session is denied even before the browser cookie expires",
  { skip: !fixtureDatabase },
  async () => {
    assert.match(
      fixtureDatabase,
      /^sports_auth_[a-z0-9_]+$/,
      "Use a dedicated local authentication fixture database",
    );
    const client = browser();
    assert.equal(
      (
        await client("/api/auth/login", {
          body: { email, password },
          headers: await csrf(client),
        })
      ).status,
      204,
    );
    assert.equal((await client("/api/auth/session")).status, 200);

    execFileSync(
      "docker",
      [
        "compose",
        "exec",
        "-T",
        "postgres",
        "sh",
        "-c",
        'psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$1"',
        "sh",
        fixtureDatabase,
      ],
      {
        input:
          'UPDATE "AdministratorSessions" SET "ExpiresAt" = now() - interval \x271 minute\x27;\n',
        stdio: ["pipe", "pipe", "pipe"],
      },
    );

    assert.equal((await client("/api/auth/session")).status, 401);
  },
);

test("login attempts are throttled", async () => {
  const client = browser();
  const headers = await csrf(client);
  let status = 0;
  for (let attempt = 0; attempt < 11 && status !== 429; attempt += 1) {
    const response = await client("/api/auth/login", {
      body: { email, password: "wrong" },
      headers,
    });
    status = response.status;
    assert.ok(
      status === 401 || status === 429,
      `Unexpected HTTP status ${status}`,
    );
  }
  assert.equal(status, 429);
});
