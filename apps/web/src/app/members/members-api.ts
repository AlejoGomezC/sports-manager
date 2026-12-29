import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

export type MemberStatus = 'active' | 'inactive';

export interface AthleteSummary {
  id: string;
  firstNames: string;
  lastNames: string;
  status: MemberStatus;
}
export const documentTypes = [
  { code: 'RC', label: 'Registro civil de nacimiento' },
  { code: 'TI', label: 'Tarjeta de identidad' },
  { code: 'CC', label: 'Cédula de ciudadanía' },
  { code: 'TE', label: 'Tarjeta de extranjería' },
  { code: 'CE', label: 'Cédula de extranjería' },
  { code: 'PP', label: 'Pasaporte' },
] as const;

export interface ContactInput {
  firstNames: string;
  lastNames: string | null;
  documentType: string | null;
  documentNumber: string | null;
  phone: string;
  email: string | null;
}
export interface Contact extends ContactInput {
  id: string;
  hasGuardianRole: boolean;
  legacyDocumentType: string | null;
}
export interface Responsibilities {
  relationship: string | null;
  isGuardian: boolean;
  isPrimaryContact: boolean;
  isResponsibleForPayment: boolean;
  isEmergencyContact: boolean;
}
export type ContactLinkInput = Responsibilities &
  ({ contactId: string } | { contact: ContactInput });
export interface ContactLink extends Responsibilities {
  contact: Contact;
  legacyEmergencyRelationship: string | null;
}

export const trainingDays = [
  { value: 1, label: 'Monday', short: 'Mon' },
  { value: 2, label: 'Tuesday', short: 'Tue' },
  { value: 3, label: 'Wednesday', short: 'Wed' },
  { value: 4, label: 'Thursday', short: 'Thu' },
  { value: 5, label: 'Friday', short: 'Fri' },
  { value: 6, label: 'Saturday', short: 'Sat' },
  { value: 7, label: 'Sunday', short: 'Sun' },
] as const;

export const scheduleOptions = [
  { value: 'weekday', label: 'Weekdays only' },
  { value: 'weekend', label: 'Weekends only' },
  { value: 'both', label: 'Weekdays and weekends' },
  { value: 'none', label: 'No schedule' },
] as const;

export type ScheduleClassification = (typeof scheduleOptions)[number]['value'];

interface TrainingSummary {
  frequency: number;
  totalMinutes: number;
  classification: ScheduleClassification;
}

export interface TrainingSlot {
  day: number;
  start: string;
  end: string;
}

export interface TrainingSchedule extends TrainingSummary {
  slots: TrainingSlot[];
}

export interface DirectoryAthlete extends AthleteSummary, TrainingSummary {
  age: number;
  documentType: string | null;
  documentNumber: string;
  enrollmentDate: string;
}

export interface DirectoryPage {
  items: DirectoryAthlete[];
  page: number;
  pageSize: number;
  totalMatches: number;
  counts: { total: number; active: number; inactive: number; under18: number };
}

export interface DirectoryQuery {
  q: string;
  status: string;
  age: string;
  documentType: string;
  enrolledFrom: string;
  enrolledTo: string;
  schedule: string;
  days: number[];
  trainingFrom: string;
  trainingTo: string;
  sort: string;
  page: number;
}

export function trainingDuration(minutes: number): string {
  const hours = Math.floor(minutes / 60);
  const remainder = minutes % 60;
  return (
    [hours ? hours + ' h' : '', remainder ? remainder + ' min' : ''].filter(Boolean).join(' ') ||
    '0 h'
  );
}

export function scheduleLabel(value: ScheduleClassification): string {
  return scheduleOptions.find((option) => option.value === value)?.label ?? 'No schedule';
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
  contacts: ContactLinkInput[];
}
export interface AthleteProfile
  extends Omit<AthleteInput, 'contacts' | 'documentType'>, AthleteSummary {
  age: number;
  hasPhoto: boolean;
  documentType: string | null;
  legacyDocumentType: string | null;
  contacts: ContactLink[];
}

const base = '/api/members';

@Injectable({ providedIn: 'root' })
export class MembersApi {
  private readonly http = inject(HttpClient);

  directory(query: DirectoryQuery): Observable<DirectoryPage> {
    let params = new HttpParams();
    for (const [name, value] of Object.entries(query)) {
      if (Array.isArray(value)) {
        for (const day of query.days) params = params.append(name, day);
      } else if (typeof value === 'string' || typeof value === 'number') {
        if (value !== '') params = params.set(name, value);
      }
    }
    return this.http.get<DirectoryPage>(base + '/directory', { params });
  }

  setStatus(id: string, status: MemberStatus): Observable<void> {
    return this.write<void>('PUT', this.athleteUrl(id) + '/status', { status });
  }

  schedule(id: string): Observable<TrainingSchedule> {
    return this.http.get<TrainingSchedule>(this.athleteUrl(id) + '/schedule');
  }

  saveSchedule(id: string, slots: TrainingSlot[]): Observable<TrainingSchedule> {
    return this.write<TrainingSchedule>('PUT', this.athleteUrl(id) + '/schedule', { slots });
  }

  athlete(id: string): Observable<AthleteProfile> {
    return this.http.get<AthleteProfile>(this.athleteUrl(id));
  }

  contacts(): Observable<Contact[]> {
    return this.http.get<Contact[]>(base + '/contacts');
  }

  contact(id: string): Observable<Contact> {
    return this.http.get<Contact>(base + '/contacts/' + encodeURIComponent(id));
  }

  saveAthlete(input: AthleteInput, id?: string): Observable<AthleteProfile> {
    return this.write<AthleteProfile>(
      id ? 'PUT' : 'POST',
      id ? this.athleteUrl(id) : base + '/athletes',
      input,
    );
  }

  saveContact(id: string, input: ContactInput): Observable<Contact> {
    return this.write<Contact>('PUT', base + '/contacts/' + encodeURIComponent(id), input);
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

export function contactFields(data: FormData): ContactInput {
  return {
    firstNames: field(data, 'firstNames'),
    lastNames: field(data, 'lastNames') || null,
    documentType: field(data, 'documentType') || null,
    documentNumber: field(data, 'documentNumber') || null,
    phone: field(data, 'phone'),
    email: field(data, 'email') || null,
  };
}
