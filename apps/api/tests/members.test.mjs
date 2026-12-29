import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const origin = process.env.SPORTS_AUTH_TEST_URL ?? "http://localhost:5174";
const email = process.env.SPORTS_AUTH_TEST_EMAIL ?? "admin@example.test";
const passwordFile = process.env.SPORTS_AUTH_TEST_PASSWORD_FILE;
assert.ok(
  passwordFile,
  "Set SPORTS_AUTH_TEST_PASSWORD_FILE for a fictional administrator fixture.",
);
const password = readFileSync(passwordFile, "utf8");
const base = "/api/members";
const athleteUrl = (id) => `${base}/athletes/${id}`;
const guardianUrl = (id) => `${base}/guardians/${id}`;

function requestClient() {
  const cookies = new Map();
  return async (path, { method = "GET", json, body, headers = {} } = {}) => {
    const response = await fetch(new URL(path, origin), {
      method,
      headers: {
        ...(json === undefined ? {} : { "Content-Type": "application/json" }),
        Cookie: [...cookies]
          .map(([key, value]) => `${key}=${value}`)
          .join("; "),
        ...headers,
      },
      body: json === undefined ? body : JSON.stringify(json),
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
  return { "X-Sports-CSRF": (await response.json()).token };
}

async function administrator() {
  const client = requestClient();
  const login = await client("/api/auth/login", {
    method: "POST",
    headers: await csrf(client),
    json: { email, password },
  });
  assert.equal(
    login.status,
    204,
    "Expected valid credentials for the isolated fixture; check rate-limit window.",
  );
  return { client, headers: await csrf(client) };
}

function athlete(documentNumber, fields = {}) {
  return {
    firstNames: "Isabel",
    lastNames: "Torres",
    documentType: "passport",
    documentNumber,
    dateOfBirth: "1991-01-15",
    enrollmentDate: "2024-08-01",
    status: "active",
    ...fields,
  };
}

function guardian(documentNumber, fields = {}) {
  return {
    firstNames: "Daniela",
    lastNames: "Torres",
    documentType: "passport",
    documentNumber,
    phone: "+57 555 0100",
    ...fields,
  };
}

function link(guardianId, relationship = "Parent", flags = {}) {
  return { guardianId, relationship, ...flags };
}

async function expectStatus(response, expected) {
  assert.equal(
    response.status,
    expected,
    `${new URL(response.url).pathname}: expected HTTP ${expected}`,
  );
  return response;
}

test("member routes, photos, and writes reject unauthenticated or missing CSRF requests", async () => {
  const anonymous = requestClient();
  const unknown = randomUUID();
  for (const path of [
    `${base}/athletes`,
    athleteUrl(unknown),
    `${athleteUrl(unknown)}/photo`,
    `${base}/guardians`,
    guardianUrl(unknown),
  ]) {
    await expectStatus(await anonymous(path), 401);
  }
  await expectStatus(
    await anonymous(`${base}/athletes`, {
      method: "POST",
      json: athlete(unknown),
    }),
    401,
  );

  const { client } = await administrator();
  await expectStatus(
    await client(`${base}/athletes`, {
      method: "POST",
      json: athlete(unknown),
    }),
    400,
  );
  await expectStatus(
    await client(`${athleteUrl(unknown)}/photo`, { method: "DELETE" }),
    400,
  );
  await expectStatus(await client(athleteUrl(unknown)), 404);
});

test("age validation, normalized uniqueness, shared guardian edits, and atomic relationship updates", async () => {
  const { client, headers } = await administrator();
  const fixture = randomUUID().slice(0, 12);
  const minor = athlete(`${fixture}-minor`, { dateOfBirth: "2015-12-15" });
  const createAthlete = (json) =>
    client(`${base}/athletes`, { method: "POST", headers, json });
  const createGuardian = (json) =>
    client(`${base}/guardians`, { method: "POST", headers, json });

  const missing = await expectStatus(await createAthlete(minor), 400);
  assert.ok((await missing.json()).errors.guardians);
  const badDates = await expectStatus(
    await createAthlete({ ...minor, enrollmentDate: "2000-01-01" }),
    400,
  );
  assert.ok((await badDates.json()).errors.enrollmentDate);
  const missingGuardian = await expectStatus(
    await createAthlete({
      ...minor,
      guardians: [link(randomUUID())],
    }),
    400,
  );
  assert.ok((await missingGuardian.json()).errors.guardians);

  const document = `${fixture}-guardian`;
  const createdGuardian = await expectStatus(
    await createGuardian(guardian(document)),
    201,
  );
  const shared = await createdGuardian.json();
  await expectStatus(
    await createGuardian(
      guardian(` ${document.toUpperCase()} `, { documentType: " PASSPORT " }),
    ),
    409,
  );

  const adultInput = athlete(`${fixture}-adult`);
  const adultResponse = await expectStatus(
    await createAthlete(adultInput),
    201,
  );
  const adult = await adultResponse.json();
  assert.deepEqual(adult.guardians, []);
  assert.ok(adult.age >= 18);
  await expectStatus(
    await createAthlete({
      ...adultInput,
      documentNumber: adultInput.documentNumber.toUpperCase(),
    }),
    409,
  );

  const guardianCount = (await (await client(`${base}/guardians`)).json())
    .length;
  const rejected = await expectStatus(
    await createAthlete({
      ...minor,
      documentNumber: adultInput.documentNumber,
      guardians: [
        { guardian: guardian(`${fixture}-rollback`), relationship: "Parent" },
      ],
    }),
    409,
  );
  assert.equal(
    (await (await client(`${base}/guardians`)).json()).length,
    guardianCount,
    "No inline guardian should survive a failed athlete write",
  );
  assert.ok(!(await rejected.text()).includes(adultInput.documentNumber));

  const inline = guardian(`${fixture}-inline`, { firstNames: "Renata" });
  const linked = {
    ...minor,
    guardians: [
      link(shared.id, "Parent", { isPrimaryContact: true }),
      { guardian: inline, relationship: "Aunt", isResponsibleForPayment: true },
    ],
  };
  const repeatedGuardian = await expectStatus(
    await createAthlete({
      ...minor,
      guardians: [link(shared.id), link(shared.id, "Sibling")],
    }),
    400,
  );
  assert.ok((await repeatedGuardian.json()).errors.guardians);
  const created = await expectStatus(await createAthlete(linked), 201);
  const profile = await created.json();
  assert.ok(profile.age < 18);
  assert.equal(profile.guardians.length, 2);
  assert.deepEqual(
    profile.guardians.map((item) => [
      item.guardian.id === shared.id,
      item.isPrimaryContact,
      item.isResponsibleForPayment,
    ]),
    [
      [true, true, false],
      [false, false, true],
    ],
  );

  await expectStatus(
    await client(athleteUrl(adult.id), {
      method: "PUT",
      headers,
      json: {
        ...adultInput,
        email: "isabel@example.test",
        address: "12 Example Lane",
        dominantHand: "Left",
        notes: "Fictional training schedule.",
        emergencyContact: {
          name: "Sam Torres",
          phone: "+57 555 0101",
          relationship: "Sibling",
        },
        guardians: [
          link(shared.id, "Sibling", { isResponsibleForPayment: true }),
        ],
      },
    }),
    200,
  );
  const editedAdult = await (await client(athleteUrl(adult.id))).json();
  assert.equal(editedAdult.id, adult.id);
  assert.equal(editedAdult.email, "isabel@example.test");
  assert.equal(editedAdult.emergencyContact.name, "Sam Torres");
  const newGuardian = guardian(document, { phone: "+57 555 0199" });
  await expectStatus(
    await client(guardianUrl(shared.id), {
      method: "PUT",
      headers,
      json: newGuardian,
    }),
    200,
  );
  for (const id of [adult.id, profile.id]) {
    const response = await expectStatus(await client(athleteUrl(id)), 200);
    assert.equal(response.headers.get("cache-control"), "no-store");
    const result = await response.json();
    const association = result.guardians.find(
      (item) => item.guardian.id === shared.id,
    );
    assert.equal(association.guardian.phone, newGuardian.phone);
    assert.equal(
      association.relationship,
      id === adult.id ? "Sibling" : "Parent",
    );
  }

  await expectStatus(
    await client(athleteUrl(profile.id), {
      method: "PUT",
      headers,
      json: { ...minor, guardians: [] },
    }),
    400,
  );
  assert.equal(
    (await (await client(athleteUrl(profile.id))).json()).guardians.length,
    2,
  );
  await expectStatus(
    await client(athleteUrl(profile.id), {
      method: "PUT",
      headers,
      json: {
        ...minor,
        guardians: [link(shared.id, "Parent", { isPrimaryContact: true })],
      },
    }),
    200,
  );
  assert.deepEqual(
    (await (await client(athleteUrl(profile.id))).json()).guardians.map(
      (item) => item.guardian.id,
    ),
    [shared.id],
  );
});

test("private bounded photo upload, retrieval, replacement and removal", async () => {
  const { client, headers } = await administrator();
  const response = await expectStatus(
    await client(`${base}/athletes`, {
      method: "POST",
      headers,
      json: athlete(randomUUID()),
    }),
    201,
  );
  const profile = await response.json();
  const url = `${athleteUrl(profile.id)}/photo`;
  const putPhoto = (body, mediaType) =>
    client(url, {
      method: "PUT",
      headers: { ...headers, "Content-Type": mediaType },
      body,
    });
  const png = Buffer.from(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+yBLEAAAAASUVORK5CYII=",
    "base64",
  );
  await expectStatus(
    await putPhoto(Buffer.from("not an image"), "image/png"),
    400,
  );
  await expectStatus(await putPhoto(png, "image/svg+xml"), 400);
  await expectStatus(
    await putPhoto(Buffer.alloc(2 * 1024 * 1024 + 1), "image/png"),
    413,
  );
  await expectStatus(await putPhoto(png, "image/png"), 204);
  await expectStatus(await putPhoto(png, "image/png"), 204);
  await expectStatus(await requestClient()(url), 401);
  const retrieved = await expectStatus(await client(url), 200);
  assert.equal(retrieved.headers.get("x-content-type-options"), "nosniff");
  assert.equal(retrieved.headers.get("cache-control"), "no-store");
  assert.equal(retrieved.headers.get("content-type"), "image/png");
  assert.deepEqual(Buffer.from(await retrieved.arrayBuffer()), png);
  assert.equal(
    (await (await client(athleteUrl(profile.id))).json()).hasPhoto,
    true,
  );

  await expectStatus(await client(url, { method: "DELETE", headers }), 204);
  await expectStatus(await client(url), 404);
  assert.equal(
    (await (await client(athleteUrl(profile.id))).json()).hasPhoto,
    false,
  );
});
