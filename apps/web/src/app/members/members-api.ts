import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { spanishProblem } from '../shared/spanish';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

export type MemberStatus = 'active' | 'inactive' | 'suspended';

interface LifecycleChange {
  effectiveFrom: string;
  status: MemberStatus;
  returnDate: string | null;
  reason: string | null;
  superseded: boolean;
}

interface Lifecycle {
  today: string;
  status: MemberStatus;
  changes: LifecycleChange[];
}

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
  { value: 1, label: 'Lunes', short: 'Lun' },
  { value: 2, label: 'Martes', short: 'Mar' },
  { value: 3, label: 'Miércoles', short: 'Mié' },
  { value: 4, label: 'Jueves', short: 'Jue' },
  { value: 5, label: 'Viernes', short: 'Vie' },
  { value: 6, label: 'Sábado', short: 'Sáb' },
  { value: 7, label: 'Domingo', short: 'Dom' },
] as const;

export const scheduleOptions = [
  { value: 'weekday', label: 'Entre semana' },
  { value: 'weekend', label: 'Fines de semana' },
  { value: 'both', label: 'Entre semana y fines de semana' },
  { value: 'none', label: 'Sin horario' },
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
  counts: { total: number; active: number; inactive: number; suspended: number; under18: number };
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
  return scheduleOptions.find((option) => option.value === value)?.label ?? 'Sin horario';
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

  setStatus(id: string, status: 'active' | 'inactive'): Observable<void> {
    return this.write<void>('PUT', this.athleteUrl(id) + '/status', { status });
  }

  lifecycle(id: string): Observable<Lifecycle> {
    return this.http.get<Lifecycle>(this.athleteUrl(id) + '/lifecycle');
  }

  suspend(
    id: string,
    input: { startDate: string; returnDate: string | null; reason: string },
  ): Observable<Lifecycle> {
    return this.write('PUT', this.athleteUrl(id) + '/suspension', input);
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
    return 'Tu sesión terminó. Inicia sesión de nuevo.';
  if (error.status === 404) return 'No se encontró el registro.';
  const conflict =
    'El documento ya existe o el registro cambió. Revisa los datos e inténtalo de nuevo.';
  return spanishProblem(error.error, error.status === 409 ? conflict : fallback);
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
