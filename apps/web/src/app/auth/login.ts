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
      ? 'No se puede iniciar sesión en este momento. Inténtalo de nuevo en unos minutos.'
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
              'No se pudo guardar la sesión. Verifica que las cookies estén habilitadas e inténtalo de nuevo.',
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
        return 'Revisa el correo y la contraseña e inténtalo de nuevo.';
      case 401:
        return 'El correo o la contraseña no son correctos.';
      case 409:
        return 'Ya hay una sesión iniciada. Recarga la página para continuar.';
      case 429:
        return 'Demasiados intentos. Espera un minuto e inténtalo de nuevo.';
      default:
        return 'No se puede iniciar sesión en este momento. Inténtalo de nuevo en unos minutos.';
    }
  }
}
