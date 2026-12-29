import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const origin = process.env.SPORTS_AUTH_TEST_URL ?? "http://localhost:5174";
const plans = "/api/finances/plans";
const athletes = "/api/members/athletes";

function client() {
  const cookies = new Map();
  return async (path, method = "GET", json, token) => {
    const response = await fetch(new URL(path, origin), {
      method,
      headers: {
        Cookie: [...cookies.values()].join("; "),
        ...(json === undefined ? {} : { "Content-Type": "application/json" }),
        ...(token ? { "X-Sports-CSRF": token } : {}),
      },
      body: json === undefined ? undefined : JSON.stringify(json),
      redirect: "manual",
    });
    for (const header of response.headers.getSetCookie()) {
      const cookie = header.split(";", 1)[0];
      cookies.set(cookie.split("=", 1)[0], cookie);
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

async function csrf(send) {
  return (await expect(await send("/api/auth/csrf"), 200)).token;
}

function nextDay(value) {
  const date = new Date(value);
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
}

test("effective terms preserve independent schedules, history and protected access", async () => {
  const passwordFile = process.env.SPORTS_AUTH_TEST_PASSWORD_FILE;
  assert.ok(
    passwordFile,
    "Set SPORTS_AUTH_TEST_PASSWORD_FILE for an isolated fixture.",
  );
  const send = client();
  const missing = `/api/finances/athletes/${randomUUID()}/membership`;
  await expect(await send(plans), 401);
  await expect(await send(plans, "POST", {}), 401);
  await expect(await send(missing), 401);
  await expect(
    await send(
      "/api/auth/login",
      "POST",
      {
        email: process.env.SPORTS_AUTH_TEST_EMAIL ?? "admin@example.test",
        password: readFileSync(passwordFile, "utf8"),
      },
      await csrf(send),
    ),
    204,
  );

  const token = await csrf(send);
  const write = (path, json, method = "PUT") => send(path, method, json, token);
  const read = async (path) => expect(await send(path), 200);
  await expect(await send(plans, "POST", {}), 400);
  await expect(await send(missing), 404);
  const { today } = await read(plans);
  const tomorrow = nextDay(today);
  const suffix = randomUUID().slice(0, 8);
  const planInput = {
    id: randomUUID(),
    name: `Weekend ${suffix}`,
    suggestedSchedule: "Saturday and Sunday",
    effectiveFrom: today,
    amount: 190000,
  };
  for (const amount of [0, -1, 190000.001]) {
    await expect(await write(plans, { ...planInput, amount }, "POST"), 400);
  }
  const plan = await expect(await write(plans, planInput, "POST"), 201);
  const planPath = `${plans}/${plan.id}`;
  assert.equal(
    (await expect(await write(plans, planInput, "POST"), 201)).id,
    plan.id,
  );
  assert.equal((await read(planPath)).id, plan.id);
  const edited = await expect(
    await write(planPath, {
      name: plan.name,
      suggestedSchedule: "Weekend mornings",
      isArchived: false,
      revision: plan.revision,
    }),
    200,
  );
  assert.equal(edited.suggestedSchedule, "Weekend mornings");

  async function createAthlete() {
    return expect(
      await write(
        athletes,
        {
          firstNames: "Fixture",
          lastNames: "Athlete",
          documentType: "CC",
          documentNumber: randomUUID(),
          dateOfBirth: "1990-05-05",
          enrollmentDate: today,
          status: "active",
          contacts: [],
        },
        "POST",
      ),
      201,
    );
  }
  const [first, second, custom] = await Promise.all([
    createAthlete(),
    createAthlete(),
    createAthlete(),
  ]);
  const membership = (athlete) =>
    `/api/finances/athletes/${athlete.id}/membership`;
  const schedulePath = `${athletes}/${first.id}/schedule`;
  const schedule = await expect(
    await write(schedulePath, {
      slots: [{ day: 2, start: "09:00", end: "10:00" }],
    }),
    200,
  );
  for (const athlete of [first, second]) {
    const path = membership(athlete);
    assert.equal((await read(path)).current, null);
    const assigned = await expect(
      await write(`${path}/${today}`, { kind: "plan", planId: plan.id }),
      200,
    );
    assert.equal(assigned.current.amount, 190000);
  }
  const customPath = membership(custom);
  await expect(
    await write(`${customPath}/${today}`, { kind: "custom", amount: 285000 }),
    200,
  );

  const impact = await read(`${planPath}/rate-impact/${tomorrow}`);
  assert.equal(impact.assignedAthleteCount, 2);
  const ratePath = `${planPath}/rates/${tomorrow}`;
  const rate = { amount: 240000, expectedAssignedAthleteCount: 2 };
  await expect(
    await write(ratePath, { ...rate, expectedAssignedAthleteCount: 1 }),
    409,
  );
  const changed = await expect(await write(ratePath, rate), 200);
  assert.equal(changed.assignedAthleteCount, 2);
  assert.deepEqual(
    changed.rates.toSorted((a, b) =>
      a.effectiveFrom.localeCompare(b.effectiveFrom),
    ),
    [
      { effectiveFrom: today, amount: 190000 },
      { effectiveFrom: tomorrow, amount: 240000 },
    ],
  );
  await expect(await write(ratePath, rate), 200);
  await expect(await write(ratePath, { ...rate, amount: 250000 }), 409);
  const laterPath = `${planPath}/rates/${nextDay(tomorrow)}`;
  const races = await Promise.all([
    write(laterPath, { ...rate, amount: 241000 }),
    write(laterPath, { ...rate, amount: 242000 }),
  ]);
  assert.deepEqual(races.map((response) => response.status).sort(), [200, 409]);
  assert.equal((await read(membership(first))).current.amount, 190000);
  assert.equal((await read(customPath)).current.amount, 285000);
  const future = await expect(
    await write(`${membership(first)}/${tomorrow}`, {
      kind: "plan",
      planId: plan.id,
    }),
    200,
  );
  assert.equal(
    future.changes.find((change) => change.effectiveFrom === tomorrow)?.amount,
    240000,
  );
  assert.deepEqual(await read(schedulePath), schedule);

  const latest = (await read(plans)).plans.find(
    (entry) => entry.id === plan.id,
  );
  const archived = await expect(
    await write(planPath, {
      name: latest.name,
      suggestedSchedule: latest.suggestedSchedule,
      isArchived: true,
      revision: latest.revision,
    }),
    200,
  );
  assert.equal(archived.isArchived, true);
  await expect(
    await write(`${customPath}/${tomorrow}`, { kind: "plan", planId: plan.id }),
    409,
  );
  assert.equal((await read(membership(second))).current.planId, plan.id);
});
