import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Observable, finalize } from 'rxjs';
import { AthleteMembership } from '../finances/athlete-membership';
import { AthleteBilling } from '../finances/athlete-billing';
import { AthleteLifecycle } from './athlete-lifecycle';
import { AthleteSchedule } from './athlete-schedule';
import { MemberStatus, MembersApi, memberError } from './members-api';

@Component({
  selector: 'app-athlete-profile',
  imports: [
    DatePipe,
    RouterLink,
    AthleteSchedule,
    AthleteMembership,
    AthleteBilling,
    AthleteLifecycle,
  ],
  templateUrl: './athlete-profile.html',
  styleUrl: './members.css',
})
export class AthleteProfilePage {
  private readonly api = inject(MembersApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly statuses: Readonly<Record<MemberStatus, string>> = {
    active: 'Activo',
    inactive: 'Inactivo',
    suspended: 'Suspendido',
  };

  readonly id = input.required<string>();
  protected readonly profile = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.api.athlete(params),
  });
  private readonly photoOverride = signal<{ id: string; exists: boolean; revision: number } | null>(
    null,
  );
  protected readonly photo = computed(() => {
    const profile = this.profile.hasValue() ? this.profile.value() : null;
    if (!profile) return null;
    const override = this.photoOverride();
    if (override?.id === profile.id) {
      return override.exists ? this.api.photoUrl(profile.id) + '?v=' + override.revision : null;
    }
    return profile.hasPhoto ? this.api.photoUrl(profile.id) : null;
  });
  protected readonly busy = signal(false);
  protected readonly photoError = signal('');
  protected readonly loadError = computed(() =>
    memberError(this.profile.error(), 'No se pudo cargar el perfil del deportista.'),
  );

  protected choosePhoto(input: HTMLInputElement): void {
    const photo = input.files?.item(0);
    input.value = '';
    if (!photo || this.busy()) return;
    if (!['image/jpeg', 'image/png'].includes(photo.type) || photo.size > 2 * 1024 * 1024) {
      this.photoError.set('Selecciona una imagen JPEG o PNG de hasta 2 MB.');
      return;
    }

    const id = this.id();
    this.changePhoto(id, this.api.savePhoto(id, photo), true);
  }

  protected removePhoto(): void {
    if (this.busy()) return;
    const id = this.id();
    this.changePhoto(id, this.api.removePhoto(id), false);
  }

  private changePhoto(id: string, request: Observable<void>, exists: boolean): void {
    this.busy.set(true);
    this.photoError.set('');
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.photoOverride.set({ id, exists, revision: Date.now() }),
        error: (error: unknown) =>
          this.photoError.set(memberError(error, 'No se pudo actualizar la foto.')),
      });
  }
}
