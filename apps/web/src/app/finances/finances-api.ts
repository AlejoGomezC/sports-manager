import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

export interface Rate {
  effectiveFrom: string;
  amount: number;
}

export interface PlanDetails {
  name: string;
  suggestedSchedule: string | null;
}

export interface Plan extends PlanDetails {
  id: string;
  isArchived: boolean;
  revision: string;
  assignedAthleteCount: number;
  rates: Rate[];
}

interface Plans {
  today: string;
  plans: Plan[];
}

export type MembershipKind = 'plan' | 'custom' | 'unconfigured';
export type MembershipInput =
  { kind: 'plan'; planId: string } | { kind: 'custom'; amount: number } | { kind: 'unconfigured' };

interface MembershipChange {
  effectiveFrom: string;
  kind: MembershipKind;
  planId: string | null;
  planName: string | null;
  amount: number | null;
  rateEffectiveFrom: string | null;
}

interface Membership {
  today: string;
  current: MembershipChange | null;
  changes: MembershipChange[];
}

const base = '/api/finances';

@Injectable({ providedIn: 'root' })
export class FinancesApi {
  private readonly http = inject(HttpClient);

  plans(): Observable<Plans> {
    return this.http.get<Plans>(base + '/plans');
  }

  createPlan(details: PlanDetails & Rate & { id: string }): Observable<Plan> {
    return this.write<Plan>('POST', base + '/plans', details);
  }

  editPlan(plan: Plan, details: PlanDetails & { isArchived: boolean }): Observable<Plan> {
    return this.write<Plan>('PUT', this.planUrl(plan.id), { ...details, revision: plan.revision });
  }

  rateImpact(id: string, effectiveFrom: string): Observable<{ assignedAthleteCount: number }> {
    return this.http.get<{ assignedAthleteCount: number }>(
      this.planUrl(id) + '/rate-impact/' + encodeURIComponent(effectiveFrom),
    );
  }

  setRate(id: string, rate: Rate, expectedAssignedAthleteCount: number): Observable<Plan> {
    return this.write<Plan>(
      'PUT',
      this.planUrl(id) + '/rates/' + encodeURIComponent(rate.effectiveFrom),
      { amount: rate.amount, expectedAssignedAthleteCount },
    );
  }

  membership(athleteId: string): Observable<Membership> {
    return this.http.get<Membership>(this.membershipUrl(athleteId));
  }

  setMembership(
    athleteId: string,
    effectiveFrom: string,
    membership: MembershipInput,
  ): Observable<Membership> {
    return this.write<Membership>(
      'PUT',
      this.membershipUrl(athleteId) + '/' + encodeURIComponent(effectiveFrom),
      membership,
    );
  }

  private planUrl(id: string): string {
    return base + '/plans/' + encodeURIComponent(id);
  }

  private membershipUrl(athleteId: string): string {
    return base + '/athletes/' + encodeURIComponent(athleteId) + '/membership';
  }

  private write<T>(method: 'POST' | 'PUT', url: string, body: object): Observable<T> {
    return this.http
      .get<{ token: string }>('/api/auth/csrf')
      .pipe(
        switchMap(({ token }) =>
          this.http.request<T>(method, url, { body, headers: { 'X-Sports-CSRF': token } }),
        ),
      );
  }
}

export function financeError(error: unknown, fallback: string): string {
  if (!(error instanceof HttpErrorResponse)) return fallback;
  if (error.status === 401 || error.status === 403) {
    return 'Your session is no longer authorized. Sign in again.';
  }
  const problem: unknown = error.error;
  if (typeof problem !== 'object' || problem === null) return fallback;
  if ('errors' in problem && typeof problem.errors === 'object' && problem.errors !== null) {
    const messages = Object.values(problem.errors)
      .flatMap((value: unknown) => (Array.isArray(value) ? value : []))
      .filter((value: unknown): value is string => typeof value === 'string');
    if (messages.length) return messages.join(' ');
  }
  if ('detail' in problem && typeof problem.detail === 'string') return problem.detail;
  return fallback;
}

export function rateOn(rates: Rate[], date: string): Rate | undefined {
  return rates.reduce<Rate | undefined>(
    (latest, rate) =>
      rate.effectiveFrom <= date && (!latest || rate.effectiveFrom > latest.effectiveFrom)
        ? rate
        : latest,
    undefined,
  );
}

export function textField(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === 'string' ? value.trim() : '';
}
