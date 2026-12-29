import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { GuardianFields } from './guardian-fields';
import { MembersApi, guardianFields, memberError } from './members-api';

@Component({
  selector: 'app-guardian-form',
  imports: [GuardianFields, RouterLink],
  templateUrl: './guardian-form.html',
  styleUrl: './members.css',
})
export class GuardianForm {
  private readonly api = inject(MembersApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();
  readonly guardianId = input.required<string>();
  protected readonly guardian = rxResource({
    params: () => this.guardianId(),
    stream: ({ params }) => this.api.guardian(params),
  });
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected submit(event: SubmitEvent, form: HTMLFormElement): void {
    event.preventDefault();
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api
      .saveGuardian(this.guardianId(), guardianFields(new FormData(form)))
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => void this.router.navigate(['/members', this.id()]),
        error: (error: unknown) =>
          this.error.set(memberError(error, 'The guardian could not be saved.')),
      });
  }
}
