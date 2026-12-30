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
const directory = base + "/directory";
const athletes = base + "/athletes";

function makeClient() {
  const cookies = new Map();
  return async (path, { method = "GET", json, headers } = {}) => {
    const response = await fetch(new URL(path, origin), {
      method,
      headers: {
        ...(json === undefined ? {} : { "Content-Type": "application/json" }),
        Cookie: [...cookies]
          .map(([key, value]) => `${key}=${value}`)
          .join("; "),
        ...headers,
      },
      body: json === undefined ? undefined : JSON.stringify(json),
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

async function expect(response, status) {
  const body = await response.text();
  assert.equal(
    response.status,
    status,
    `${new URL(response.url).pathname}: ${body}`,
  );
  return body ? JSON.parse(body) : undefined;
}

async function csrf(get) {
  return {
    "X-Sports-CSRF": (await expect(await get("/api/auth/csrf"), 200)).token,
  };
}

test("directory filters/search/counts and protected lifecycle and recurring schedules", async () => {
  const anonymous = makeClient();
  const missingAthlete = `${athletes}/${randomUUID()}`;
  await expect(await anonymous(directory), 401);
  await expect(await anonymous(missingAthlete + "/schedule"), 401);
  await expect(
    await anonymous(missingAthlete + "/status", {
      method: "PUT",
      json: { status: "inactive" },
    }),
    401,
  );

  const get = makeClient();
  await expect(
    await get("/api/auth/login", {
      method: "POST",
      json: { email, password },
      headers: await csrf(get),
    }),
    204,
  );
  const headers = await csrf(get);
  const write = (path, json, method = "PUT") =>
    get(path, { method, json, headers });
  const token = randomUUID().slice(0, 8);
  const documentPrefix = `DIRECTORY-${token}`;
  const guardian = {
    relationship: "Aunt",
    isGuardian: true,
    contact: {
      firstNames: "María",
      lastNames: `Sánchez ${token}`,
      documentType: "CC",
      documentNumber: documentPrefix + "G",
      phone: "+57 300 000 1000",
    },
  };
  const fixture = {
    firstNames: "Ángela",
    lastNames: "Pérez",
    documentType: "CC",
    dateOfBirth: "1997-05-05",
    enrollmentDate: "2024-08-10",
    status: "active",
    contacts: [],
    notes: "Retain during deactivation",
  };
  const minor = await expect(
    await write(
      athletes,
      {
        ...fixture,
        documentType: "TI",
        documentNumber: documentPrefix + "1",
        dateOfBirth: "2014-02-12",
        phone: "+57 (301) 555-7731",
        email: `JÚLIA.${token}@example.test`,
        contacts: [guardian],
      },
      "POST",
    ),
    201,
  );
  const adult = await expect(
    await write(
      athletes,
      {
        ...fixture,
        firstNames: "Mateo",
        documentNumber: documentPrefix + "2",
        enrollmentDate: "2024-08-11",
      },
      "POST",
    ),
    201,
  );
  const minorPath = `${athletes}/${minor.id}`;
  const adultPath = `${athletes}/${adult.id}`;
  const schedulePath = minorPath + "/schedule";
  const statusPath = minorPath + "/status";

  await expect(
    await get(statusPath, { method: "PUT", json: { status: "inactive" } }),
    400,
  );
  await expect(
    await get(schedulePath, { method: "PUT", json: { slots: [] } }),
    400,
  );
  await expect(await write(missingAthlete + "/schedule", { slots: [] }), 404);
  await expect(await write(statusPath, { status: "pending" }), 400);

  const find = async (parameters) =>
    expect(await get(`${directory}?${new URLSearchParams(parameters)}`), 200);
  const result = await find({
    q: documentPrefix.toLowerCase(),
    pageSize: "1",
    sort: "enrollment-desc",
  });
  assert.equal(result.totalMatches, 2);
  assert.equal(result.items[0].id, adult.id);
  assert.equal(
    (
      await find({
        q: documentPrefix,
        pageSize: "1",
        page: "2",
        sort: "enrollment-desc",
      })
    ).items[0].id,
    minor.id,
  );
  assert.equal(
    result.counts.total,
    result.counts.active + result.counts.inactive + result.counts.suspended,
  );
  assert.ok(result.counts.under18 >= 1);

  for (const q of [
    "angela perez",
    `maria sanchez ${token}`,
    "3015557731",
    `julia.${token}`,
  ]) {
    const filtered = await find({
      q,
      age: "minor",
      status: "active",
      documentType: "TI",
      enrolledFrom: "2024-08-10",
      enrolledTo: "2024-08-10",
    });
    assert.ok(
      filtered.items.some((athlete) => athlete.id === minor.id),
      q,
    );
    assert.ok(!filtered.items.some((athlete) => athlete.id === adult.id), q);
  }
  assert.equal(
    (await find({ q: documentPrefix, age: "adult", documentType: "TI" }))
      .totalMatches,
    0,
  );
  assert.equal((await find({ q: documentPrefix + "%" })).totalMatches, 0);
  await expect(await get(directory + "?documentType=unknown"), 400);
  await expect(
    await get(directory + "?enrolledFrom=2025-01-01&enrolledTo=2024-01-01"),
    400,
  );
  await expect(
    await get(directory + "?days=0&trainingFrom=15:00&trainingTo=13:00"),
    400,
  );

  const slots = [
    { day: 2, start: "09:00", end: "10:15" },
    { day: 2, start: "10:15", end: "11:30" },
    { day: 6, start: "14:00", end: "15:00" },
  ];
  const schedule = await expect(await write(schedulePath, { slots }), 200);
  assert.deepEqual(schedule, {
    slots,
    frequency: 3,
    totalMinutes: 210,
    classification: "both",
  });
  await expect(
    await write(schedulePath, {
      slots: [...slots, { day: 2, start: "09:45", end: "11:45" }],
    }),
    400,
  );
  await expect(
    await write(schedulePath, {
      slots: [{ day: 1, start: "23:00", end: "01:00" }],
    }),
    400,
  );
  assert.deepEqual(await expect(await get(schedulePath), 200), schedule);

  assert.equal(
    (
      await find({
        q: documentPrefix,
        schedule: "both",
        days: "6",
        trainingFrom: "14:30",
        trainingTo: "15:30",
      })
    ).items[0].id,
    minor.id,
  );
  assert.equal(
    (
      await find({
        q: documentPrefix,
        schedule: "both",
        days: "2",
        trainingFrom: "14:30",
        trainingTo: "15:30",
      })
    ).totalMatches,
    0,
  );
  assert.equal(
    (await find({ q: documentPrefix, schedule: "none" })).items[0].id,
    adult.id,
  );
  const repeatedDays = new URLSearchParams([
    ["q", documentPrefix],
    ["days", "1"],
    ["days", "6"],
  ]);
  assert.equal((await find(repeatedDays)).items[0].id, minor.id);

  await expect(
    await write(adultPath + "/schedule", {
      slots: [{ day: 5, start: "23:00", end: "24:00" }],
    }),
    200,
  );
  assert.equal(
    (await find({ q: documentPrefix, schedule: "weekday" })).items[0].id,
    adult.id,
  );
  await expect(
    await write(adultPath + "/schedule", {
      slots: [{ day: 7, start: "00:00", end: "01:00" }],
    }),
    200,
  );
  assert.equal(
    (await find({ q: documentPrefix, schedule: "weekend" })).items[0].id,
    adult.id,
  );
  assert.deepEqual(
    await expect(await write(adultPath + "/schedule", { slots: [] }), 200),
    { slots: [], frequency: 0, totalMinutes: 0, classification: "none" },
  );

  await expect(await write(statusPath, { status: "inactive" }), 204);
  const inactive = (await find({ q: documentPrefix, status: "inactive" }))
    .items[0];
  assert.equal(inactive.id, minor.id);
  assert.equal(inactive.frequency, 3);
  const inactiveProfile = await expect(await get(minorPath), 200);
  assert.equal(inactiveProfile.notes, fixture.notes);
  assert.equal(
    inactiveProfile.contacts[0].contact.id,
    minor.contacts[0].contact.id,
  );
  await expect(await write(statusPath, { status: "active" }), 204);
  assert.equal((await expect(await get(minorPath), 200)).status, "active");
});
