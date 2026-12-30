import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { FinancesApi, MembershipKind } from './finances-api';

export type ChargeState = 'pending' | 'paid' | 'overdue' | 'suspended';
export type PaymentMethod = 'cash' | 'transfer' | 'card' | 'other';

export const paymentMethods: Readonly<Record<PaymentMethod, string>> = {
  cash: 'Efectivo',
  transfer: 'Transferencia',
  card: 'Tarjeta',
  other: 'Otro',
};

export const chargeStates: Readonly<Record<ChargeState, string>> = {
  pending: 'Pendiente',
  paid: 'Pagado',
  overdue: 'Vencido',
  suspended: 'Suspendido',
};

export interface Charge {
  id: string;
  period: string;
  dueDate: string;
  amount: number;
  state: ChargeState;
  suspensionReason: string | null;
}

export interface Payment {
  id: string;
  transactionDate: string;
  amount: number;
  method: PaymentMethod;
  periods: string[];
}

export interface PaymentCharge {
  period: string;
  amount: number;
  dueDate: string;
}

export interface PaymentRequest extends Payment {
  expectedCharges: PaymentCharge[];
}

export interface ChargePreview {
  period: string;
  dueDate: string;
  amount: number | null;
  issue: string | null;
  prorated: boolean;
}

export interface CollectionAthlete {
  athleteId: string;
  name: string;
  membershipKind: MembershipKind;
  membershipName?: string | null;
  administrativeStatus: 'active' | 'inactive' | 'suspended' | null;
  charge: Charge | null;
}

interface Collections {
  today: string;
  period: string;
  expected: number;
  collected: number;
  outstanding: number;
  overdue: number;
  athletes: CollectionAthlete[];
}

interface BillingHistory {
  today: string;
  outstanding: number;
  charges: Charge[];
  payments: Payment[];
}

const base = '/api/finances';

@Injectable({ providedIn: 'root' })
export class BillingApi {
  private readonly http = inject(HttpClient);
  private readonly finances = inject(FinancesApi);

  collections(period: string): Observable<Collections> {
    return this.http.get<Collections>(base + '/collections/' + encodeURIComponent(period));
  }

  generate(period: string): Observable<{ created: number }> {
    return this.finances.write(
      'POST',
      base + '/collections/' + encodeURIComponent(period) + '/generate',
      {},
    );
  }

  history(id: string): Observable<BillingHistory> {
    return this.http.get<BillingHistory>(this.athlete(id) + '/billing');
  }

  preview(id: string, period: string): Observable<ChargePreview> {
    return this.http.get<ChargePreview>(
      this.athlete(id) + '/charge-preview/' + encodeURIComponent(period),
    );
  }

  createCharge(
    id: string,
    preview: ChargePreview,
    amount: number | null,
    reason: string | null,
  ): Observable<Charge> {
    return this.finances.write(
      'PUT',
      this.athlete(id) + '/charges/' + encodeURIComponent(preview.period),
      {
        amount,
        reason,
        expectedAmount: preview.amount,
        expectedDueDate: preview.dueDate,
      },
    );
  }

  suspend(id: string, reason: string): Observable<Charge> {
    return this.finances.write('PUT', base + '/charges/' + encodeURIComponent(id) + '/suspension', {
      reason,
    });
  }

  pay(id: string, payment: PaymentRequest): Observable<Payment> {
    return this.finances.write('POST', this.athlete(id) + '/payments', payment);
  }

  private athlete(id: string): string {
    return base + '/athletes/' + encodeURIComponent(id);
  }
}

export function currentClubMonth(): string {
  const formatter = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Bogota',
    year: 'numeric',
    month: '2-digit',
  });
  const parts = formatter.formatToParts(new Date());
  const year = parts.find((part) => part.type === 'year')?.value;
  const month = parts.find((part) => part.type === 'month')?.value;
  return `${year}-${month}`;
}
