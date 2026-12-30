import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { readFileSync } from "node:fs";
import { test } from "node:test";

const origin = process.env.SPORTS_AUTH_TEST_URL ?? "http://localhost:5174";
const finance = "/api/finances";
const members = "/api/members/athletes";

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

function month(date, offset) {
  const value = new Date(date);
  value.setUTCDate(1);
  value.setUTCMonth(value.getUTCMonth() + offset);
  return value.toISOString().slice(0, 10);
}

function addDays(date, days) {
  const value = new Date(date);
  value.setUTCDate(value.getUTCDate() + days);
  return value.toISOString().slice(0, 10);
}

test("billing preserves distinct receipt dates, charge history, and atomic full allocations", async () => {
  assert.ok(
    process.env.SPORTS_AUTH_TEST_PASSWORD_FILE,
    "Use a fictional administrator fixture.",
  );
  const send = client();
  const unauthenticated = `${finance}/collections/2026-12-01`;
  await expect(await send(unauthenticated), 401);
  await expect(await send(`${unauthenticated}/generate`, "POST"), 401);
  const csrf = async () =>
    (await expect(await send("/api/auth/csrf"), 200)).token;
  await expect(
    await send(
      "/api/auth/login",
      "POST",
      {
        email: process.env.SPORTS_AUTH_TEST_EMAIL ?? "admin@example.test",
        password: readFileSync(
          process.env.SPORTS_AUTH_TEST_PASSWORD_FILE,
          "utf8",
        ),
      },
      await csrf(),
    ),
    204,
  );
  const token = await csrf();
  const write = (path, json, method = "PUT") => send(path, method, json, token);
  const read = async (path) => expect(await send(path), 200);
  const { today } = await read(`${finance}/plans`);
  const current = month(today, 0);
  const next = month(today, 1);
  const later = month(today, 2);
  const fourth = month(today, 3);
  const collections = `${finance}/collections/${current}`;
  const generate = `${collections}/generate`;
  await expect(await send(generate, "POST"), 400);
  const protectedRead = await send(collections);
  assert.equal(protectedRead.headers.get("cache-control"), "no-store");
  await expect(protectedRead, 200);

  const createAthlete = async (enrollmentDate, status = "active") =>
    expect(
      await write(
        members,
        {
          firstNames: "Billing",
          lastNames: "Fixture",
          documentType: "CC",
          documentNumber: randomUUID(),
          dateOfBirth: "1990-05-05",
          enrollmentDate,
          status,
          contacts: [],
        },
        "POST",
      ),
      201,
    );
  const primary = await createAthlete(current);
  const secondary = await createAthlete(current);
  const unconfigured = await createAthlete(current);
  const inactive = await createAthlete(current, "inactive");
  const athletePath = ({ id }) => `${finance}/athletes/${id}`;
  const plan = await expect(
    await write(
      `${finance}/plans`,
      {
        id: randomUUID(),
        name: `Billing fixture ${randomUUID()}`,
        effectiveFrom: today,
        amount: 190000,
      },
      "POST",
    ),
    201,
  );
  for (const athlete of [primary, secondary, inactive]) {
    await expect(
      await write(`${athletePath(athlete)}/membership/${today}`, {
        kind: "plan",
        planId: plan.id,
      }),
      200,
    );
  }
  const generated = await Promise.all([
    write(generate, undefined, "POST"),
    write(generate, undefined, "POST"),
  ]);
  assert.ok(generated.some((response) => response.status === 200));
  assert.ok(generated.every(({ status }) => status === 200 || status === 409));
  assert.deepEqual(
    await expect(await write(generate, undefined, "POST"), 200),
    { created: 0 },
  );
  const rows = (await read(collections)).athletes;
  const row = (athlete) => rows.find((entry) => entry.athleteId === athlete.id);
  const charge = row(primary).charge;
  assert.equal(charge.amount, 190000);
  assert.equal(charge.state, charge.dueDate < today ? "overdue" : "pending");
  assert.equal(row(unconfigured).membershipKind, "unconfigured");
  assert.equal(row(unconfigured).charge, null);
  assert.equal(row(inactive).charge, null);

  const paymentPath = `${athletePath(primary)}/payments`;
  const historyPath = `${athletePath(primary)}/billing`;
  const periods = [current, next, later];
  const expectedCharges = await Promise.all(
    periods.map(async (period) => {
      const { amount, dueDate } = await read(
        `${athletePath(primary)}/charge-preview/${period}`,
      );
      return { period, amount, dueDate };
    }),
  );
  const payment = {
    id: randomUUID(),
    transactionDate: today,
    amount: 570000,
    method: "transfer",
    periods,
    expectedCharges,
  };
  await expect(
    await write(paymentPath, { ...payment, amount: 569999 }, "POST"),
    409,
  );
  assert.equal(
    (await read(historyPath)).charges.length,
    1,
    "Rejected payment creates no advance charges.",
  );
  const stale = expectedCharges.map((item, index) => ({
    ...item,
    amount: item.amount + (index === 1 ? 100 : index === 2 ? -100 : 0),
  }));
  await expect(
    await write(paymentPath, { ...payment, expectedCharges: stale }, "POST"),
    409,
  );
  await expect(
    await write(
      paymentPath,
      { ...payment, periods: [current, current] },
      "POST",
    ),
    400,
  );
  const payments = await Promise.all([
    write(paymentPath, payment, "POST"),
    write(paymentPath, { ...payment, id: randomUUID() }, "POST"),
  ]);
  assert.deepEqual(
    payments.map((response) => response.status).sort(),
    [200, 409],
  );
  const accepted = await expect(
    payments.find((response) => response.status === 200),
    200,
  );
  assert.deepEqual(accepted.periods, periods);
  assert.equal(accepted.transactionDate, today);
  assert.equal(accepted.amount, 570000);
  assert.deepEqual(
    await expect(
      await write(paymentPath, { ...payment, id: accepted.id }, "POST"),
      200,
    ),
    accepted,
  );
  await expect(
    await write(`${finance}/charges/${charge.id}/suspension`, {
      reason: "Already paid",
    }),
    409,
  );
  const history = await read(historyPath);
  assert.equal(history.outstanding, 0);
  assert.deepEqual(history.payments, [accepted]);
  assert.equal(history.charges.length, 3);
  assert.ok(
    history.charges.every(
      (item) => item.state === "paid" && item.amount === 190000,
    ),
  );

  const planPath = `${finance}/plans/${plan.id}`;
  const { assignedAthleteCount } = await read(
    `${planPath}/rate-impact/${next}`,
  );
  await expect(
    await write(`${planPath}/rates/${next}`, {
      amount: 240000,
      expectedAssignedAthleteCount: assignedAthleteCount,
    }),
    200,
  );
  assert.deepEqual((await read(historyPath)).charges, history.charges);
  assert.equal(
    (await read(`${athletePath(primary)}/charge-preview/${fourth}`)).amount,
    240000,
  );
  const nextRow = (await read(`${finance}/collections/${next}`)).athletes.find(
    (entry) => entry.athleteId === primary.id,
  );
  assert.equal(nextRow.charge.state, "paid");
  assert.equal(nextRow.charge.amount, 190000);

  const secondaryHistory = `${athletePath(secondary)}/billing`;
  await expect(
    await write(`${members}/${secondary.id}/suspension`, {
      startDate: today,
      returnDate: later,
      reason: "Season break",
    }),
    200,
  );
  assert.equal(
    (await read(`${athletePath(secondary)}/charge-preview/${next}`)).amount,
    null,
  );
  assert.equal(
    (await read(`${athletePath(secondary)}/charge-preview/${later}`)).amount,
    240000,
  );
  assert.equal((await read(secondaryHistory)).outstanding, 190000);
  const settle = {
    ...payment,
    id: randomUUID(),
    periods: [current],
    amount: 190000,
    expectedCharges: expectedCharges.slice(0, 1),
  };
  await expect(
    await write(`${athletePath(secondary)}/payments`, settle, "POST"),
    200,
  );

  if (today !== current) {
    const newcomer = await createAthlete(today);
    const path = athletePath(newcomer);
    await expect(
      await write(`${path}/membership/${today}`, {
        kind: "custom",
        amount: 310000,
      }),
      200,
    );
    const missing = await read(`${path}/charge-preview/${current}`);
    assert.equal(missing.amount, null);
    assert.equal(missing.prorated, true);
    assert.match(missing.issue, /no billable/i);
    const slots = Array.from({ length: 7 }, (_, day) => ({
      day: day + 1,
      start: "10:00",
      end: "11:00",
    }));
    await expect(
      await write(`${members}/${newcomer.id}/schedule`, { slots }),
      200,
    );
    const preview = await read(`${path}/charge-preview/${current}`);
    const remaining = (new Date(next) - new Date(today)) / 86400000;
    const total = (new Date(next) - new Date(current)) / 86400000;
    assert.equal(
      preview.amount,
      Math.round((31000000 * remaining) / total) / 100,
    );
    if (Number(today.slice(-2)) > 15)
      assert.equal(preview.dueDate, addDays(today, 7));
    await expect(
      await write(`${path}/charges/${current}`, { amount: 22000 }),
      409,
    );
    await expect(
      await write(`${path}/charges/${current}`, {
        expectedAmount: preview.amount + 1,
        expectedDueDate: preview.dueDate,
      }),
      409,
    );
    const adjusted = await expect(
      await write(`${path}/charges/${current}`, {
        amount: 22000,
        reason: "Agreed first-month adjustment",
      }),
      200,
    );
    assert.equal(adjusted.amount, 22000);
    const suspended = await expect(
      await write(`${finance}/charges/${adjusted.id}/suspension`, {
        reason: "Administrative review",
      }),
      200,
    );
    assert.equal(suspended.state, "suspended");
    assert.equal((await read(`${path}/billing`)).outstanding, 0);

    const direct = await createAthlete(today);
    const directPath = athletePath(direct);
    await expect(
      await write(`${directPath}/membership/${today}`, {
        kind: "custom",
        amount: 310000,
      }),
      200,
    );
    await expect(
      await write(`${members}/${direct.id}/schedule`, { slots }),
      200,
    );
    const directPeriods = [current, next];
    const directTerms = await Promise.all(
      directPeriods.map(async (period) => {
        const { amount, dueDate } = await read(
          `${directPath}/charge-preview/${period}`,
        );
        return { period, amount, dueDate };
      }),
    );
    const directPayment = {
      id: randomUUID(),
      transactionDate: today,
      method: "transfer",
      amount: directTerms.reduce((sum, term) => sum + term.amount, 0),
      periods: directPeriods,
      expectedCharges: directTerms,
    };
    await expect(
      await write(
        `${directPath}/payments`,
        { ...directPayment, amount: 1 },
        "POST",
      ),
      409,
    );
    assert.deepEqual((await read(`${directPath}/billing`)).charges, []);
    await expect(
      await write(`${directPath}/payments`, directPayment, "POST"),
      200,
    );
    const directHistory = await read(`${directPath}/billing`);
    assert.equal(directHistory.payments.length, 1);
    assert.equal(directHistory.outstanding, 0);
    assert.equal(directHistory.charges.length, 2);
    assert.ok(directHistory.charges.every(({ state }) => state === "paid"));
  }
});
