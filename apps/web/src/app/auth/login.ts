import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, afterNextRender, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { AdministratorAuth } from './administrator-auth';

@Component({
  selector: 'app-login',
  templateUrl: './login.html',
})
export class Login {
  private readonly auth = inject(AdministratorAuth);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly heading = viewChild.required<ElementRef<HTMLHeadingElement>>('heading');
  protected readonly pending = signal(false);
  protected readonly error = signal(
    this.route.snapshot.queryParamMap.has('unavailable')
      ? 'Sign-in service is unavailable. Try again shortly.'
      : '',
  );
  protected readonly expired = this.route.snapshot.queryParamMap.has('expired');

  constructor() {
    afterNextRender(() => this.heading().nativeElement.focus());
  }

  protected submit(event: SubmitEvent, email: HTMLInputElement, password: HTMLInputElement): void {
    event.preventDefault();
    if (this.pending()) return;

    this.pending.set(true);
    this.error.set('');
    this.auth
      .signIn(email.value.trim(), password.value)
      .pipe(finalize(() => this.pending.set(false)))
      .subscribe({
        next: (session) => {
          password.value = '';
          if (session) {
            void this.router.navigateByUrl('/', { replaceUrl: true });
          } else {
            this.error.set(
              'The session could not be saved. Check that cookies are enabled and try again.',
            );
          }
        },
        error: (error: unknown) => {
          this.error.set(this.messageFor(error));
        },
      });
  }

  private messageFor(error: unknown): string {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    switch (status) {
      case 400:
        return 'Check your email and password and try again.';
      case 401:
        return 'The email or password is incorrect.';
      case 409:
        return 'A session already exists. Reload this page to continue.';
      case 429:
        return 'Too many sign-in attempts. Wait a minute and try again.';
      default:
        return 'Sign-in service is unavailable. Try again shortly.';
    }
  }
}
