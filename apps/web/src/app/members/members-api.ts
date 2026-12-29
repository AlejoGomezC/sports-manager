import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

export type MemberStatus = 'active' | 'inactive';

export interface AthleteSummary {
  id: string;
  firstNames: string;
  lastNames: string;
  status: MemberStatus;
}
export interface GuardianInput {
  firstNames: string;
  lastNames: string;
  documentType: string;
  documentNumber: string;
  phone: string;
  email: string | null;
}
export interface Guardian extends GuardianInput {
  id: string;
}
interface Relationship {
  relationship: string;
  isPrimaryContact: boolean;
  isResponsibleForPayment: boolean;
}
export type GuardianLinkInput = Relationship &
  ({ guardianId: string } | { guardian: GuardianInput });
export interface GuardianLink extends Relationship {
  guardian: Guardian;
}
export interface EmergencyContact {
  name: string;
  phone: string;
  relationship: string | null;
}
export interface AthleteInput {
  firstNames: string;
  lastNames: string;
  documentType: string;
  documentNumber: string;
  dateOfBirth: string;
  enrollmentDate: string;
  status: MemberStatus;
  sex: string | null;
  email: string | null;
  phone: string | null;
  address: string | null;
  dominantHand: string | null;
  notes: string | null;
  emergencyContact: EmergencyContact | null;
  guardians: GuardianLinkInput[];
}
export interface AthleteProfile extends Omit<AthleteInput, 'guardians'>, AthleteSummary {
  age: number;
  hasPhoto: boolean;
  guardians: GuardianLink[];
}

const base = '/api/members';

@Injectable({ providedIn: 'root' })
export class MembersApi {
  private readonly http = inject(HttpClient);

  athletes(): Observable<AthleteSummary[]> {
    return this.http.get<AthleteSummary[]>(base + '/athletes');
  }

  athlete(id: string): Observable<AthleteProfile> {
    return this.http.get<AthleteProfile>(this.athleteUrl(id));
  }

  guardians(): Observable<Guardian[]> {
    return this.http.get<Guardian[]>(base + '/guardians');
  }

  guardian(id: string): Observable<Guardian> {
    return this.http.get<Guardian>(base + '/guardians/' + encodeURIComponent(id));
  }

  saveAthlete(input: AthleteInput, id?: string): Observable<AthleteProfile> {
    return this.write<AthleteProfile>(
      id ? 'PUT' : 'POST',
      id ? this.athleteUrl(id) : base + '/athletes',
      input,
    );
  }

  saveGuardian(id: string, input: GuardianInput): Observable<Guardian> {
    return this.write<Guardian>('PUT', base + '/guardians/' + encodeURIComponent(id), input);
  }

  photoUrl(id: string): string {
    return this.athleteUrl(id) + '/photo';
  }

  savePhoto(id: string, photo: Blob): Observable<void> {
    return this.write<void>('PUT', this.photoUrl(id), photo);
  }

  removePhoto(id: string): Observable<void> {
    return this.write<void>('DELETE', this.photoUrl(id));
  }

  private athleteUrl(id: string): string {
    return base + '/athletes/' + encodeURIComponent(id);
  }

  private write<T>(method: 'POST' | 'PUT' | 'DELETE', url: string, body?: object): Observable<T> {
    return this.http.get<{ token: string }>('/api/auth/csrf').pipe(
      switchMap(({ token }) =>
        this.http.request<T>(method, url, {
          body,
          headers: { 'X-Sports-CSRF': token },
        }),
      ),
    );
  }
}

export function memberError(error: unknown, fallback: string): string {
  if (!(error instanceof HttpErrorResponse)) return fallback;
  if (error.status === 401 || error.status === 403)
    return 'Your session is no longer authorized. Sign in again.';
  if (error.status === 404) return 'This record could not be found.';
  if (error.status === 409)
    return 'A document already exists or this record changed. Check the details and try again.';
  if (error.status !== 400) return fallback;

  const problem: unknown = error.error;
  if (typeof problem !== 'object' || problem === null || !('errors' in problem)) return fallback;
  const errors = problem.errors;
  if (typeof errors !== 'object' || errors === null) return fallback;

  const messages = Object.values(errors)
    .flatMap((value: unknown) => (Array.isArray(value) ? value : []))
    .filter((value: unknown): value is string => typeof value === 'string');
  return messages.length ? messages.join(' ') : fallback;
}

export function field(data: FormData, key: string): string {
  const value = data.get(key);
  return typeof value === 'string' ? value.trim() : '';
}

export function guardianFields(data: FormData): GuardianInput {
  return {
    firstNames: field(data, 'firstNames'),
    lastNames: field(data, 'lastNames'),
    documentType: field(data, 'documentType'),
    documentNumber: field(data, 'documentNumber'),
    phone: field(data, 'phone'),
    email: field(data, 'email') || null,
  };
}
