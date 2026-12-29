import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ContactFields } from './contact-fields';
import { MembersApi, contactFields, memberError } from './members-api';

@Component({
  selector: 'app-contact-form',
  imports: [ContactFields, RouterLink],
  templateUrl: './contact-form.html',
  styleUrl: './members.css',
})
export class ContactForm {
  private readonly api = inject(MembersApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();
  readonly contactId = input.required<string>();
  protected readonly contact = rxResource({
    params: () => this.contactId(),
    stream: ({ params }) => this.api.contact(params),
  });
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected submit(event: SubmitEvent, form: HTMLFormElement): void {
    event.preventDefault();
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api
      .saveContact(this.contactId(), contactFields(new FormData(form)))
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => void this.router.navigate(['/members', this.id()]),
        error: (error: unknown) =>
          this.error.set(memberError(error, 'The contact could not be saved.')),
      });
  }
}
