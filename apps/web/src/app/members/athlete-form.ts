import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import {
  GuardianDraft,
  GuardianLinks,
  existingGuardianDraft,
  guardianLinkInput,
} from './guardian-links';
import { AthleteInput, AthleteProfile, MembersApi, field, memberError } from './members-api';

function clubDate(): string {
  const parts = new Intl.DateTimeFormat('en', {
    timeZone: 'America/Bogota',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts();
  const part = (type: string) => parts.find((value) => value.type === type)?.value;
  return [part('year'), part('month'), part('day')].join('-');
}

function ageOn(birthday: string, today: string): number | null {
  if (!birthday || birthday > today) return null;

  const dateOfBirth = new Date(birthday + 'T00:00:00Z');
  const year = Number(today.slice(0, 4));
  const anniversary = new Date(dateOfBirth);
  anniversary.setUTCFullYear(year);
  if (anniversary.getUTCMonth() !== dateOfBirth.getUTCMonth()) anniversary.setUTCDate(0);

  return (
    year - dateOfBirth.getUTCFullYear() - Number(anniversary.toISOString().slice(0, 10) > today)
  );
}

@Component({
  selector: 'app-athlete-form',
  imports: [RouterLink, GuardianLinks],
  templateUrl: './athlete-form.html',
  styleUrl: './members.css',
})
export class AthleteForm {
  private readonly api = inject(MembersApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input<string>();
  protected readonly today = clubDate();
  protected readonly profile = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.api.athlete(params),
  });
  protected readonly choices = rxResource({ stream: () => this.api.guardians() });
  protected readonly guardianLinks = signal<GuardianDraft[] | undefined>(undefined);
  protected readonly birthday = signal<string | undefined>(undefined);
  protected readonly age = computed(() =>
    ageOn(this.birthday() ?? this.loadedProfile()?.dateOfBirth ?? '', this.today),
  );
  protected readonly isMinor = computed(() => {
    const age = this.age();
    return age !== null && age < 18;
  });
  protected readonly links = computed(
    () => this.guardianLinks() ?? this.loadedProfile()?.guardians.map(existingGuardianDraft) ?? [],
  );
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected submit(event: SubmitEvent, form: HTMLFormElement, summary: HTMLElement): void {
    event.preventDefault();
    if (this.busy()) return;
    this.error.set('');

    const values = new FormData(form);
    const status = field(values, 'status');
    const input = this.buildInput(values, status === 'inactive' ? 'inactive' : 'active');
    if (this.isMinor() && !input.guardians.length) {
      this.showError('Add at least one guardian for an athlete under 18.', summary);
      return;
    }

    this.busy.set(true);
    this.api
      .saveAthlete(input, this.id())
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (athlete) => void this.router.navigate(['/members', athlete.id]),
        error: (error: unknown) =>
          this.showError(memberError(error, 'The athlete could not be saved. Try again.'), summary),
      });
  }

  private showError(message: string, summary: HTMLElement): void {
    this.error.set(message);
    summary.focus();
  }

  private loadedProfile(): AthleteProfile | undefined {
    return this.profile.hasValue() ? this.profile.value() : undefined;
  }

  private buildInput(values: FormData, status: AthleteInput['status']): AthleteInput {
    const optional = (key: string) => field(values, key) || null;
    const contactName = field(values, 'emergencyName');
    const contactPhone = field(values, 'emergencyPhone');
    const contactRelationship = optional('emergencyRelationship');

    return {
      firstNames: field(values, 'firstNames'),
      lastNames: field(values, 'lastNames'),
      documentType: field(values, 'documentType'),
      documentNumber: field(values, 'documentNumber'),
      dateOfBirth: field(values, 'dateOfBirth'),
      enrollmentDate: field(values, 'enrollmentDate'),
      status,
      sex: optional('sex'),
      email: optional('email'),
      phone: optional('phone'),
      address: optional('address'),
      dominantHand: optional('dominantHand'),
      notes: optional('notes'),
      emergencyContact:
        contactName || contactPhone || contactRelationship
          ? { name: contactName, phone: contactPhone, relationship: contactRelationship }
          : null,
      guardians: this.links().map(guardianLinkInput),
    };
  }
}
