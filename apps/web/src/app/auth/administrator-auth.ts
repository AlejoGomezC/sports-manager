import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  Observable,
  catchError,
  exhaustMap,
  map,
  of,
  switchMap,
  tap,
  throwError,
  timer,
} from 'rxjs';

interface Administrator {
  readonly email: string;
}

@Injectable({ providedIn: 'root' })
export class AdministratorAuth {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly account = signal<Administrator | null>(null);
  private sessionVersion = 0;
  readonly administrator = this.account.asReadonly();

  constructor() {
    // Recheck the server even if the administrator leaves the Overview open.
    timer(15_000, 15_000)
      .pipe(
        exhaustMap(() =>
          this.account() ? this.refresh().pipe(catchError(() => of(null))) : of(null),
        ),
      )
      .subscribe();
  }

  refresh(): Observable<Administrator | null> {
    const version = this.sessionVersion;
    return this.http.get<Administrator>('/api/auth/session').pipe(
      map((account) => {
        if (version !== this.sessionVersion) return this.account();
        this.account.set(account);
        return account;
      }),
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && (error.status === 401 || error.status === 403)) {
          if (version === this.sessionVersion) this.endSession();
          return of(this.account());
        }

        return throwError(() => error);
      }),
    );
  }

  signIn(email: string, password: string): Observable<Administrator | null> {
    return this.post('login', { email, password }).pipe(
      tap(() => this.sessionVersion++),
      switchMap(() => this.refresh()),
    );
  }

  signOut(): Observable<void> {
    return this.post('logout', {}).pipe(
      catchError((error: unknown) =>
        error instanceof HttpErrorResponse && error.status === 401
          ? of(undefined)
          : throwError(() => error),
      ),
      tap(() => this.endSession(false)),
    );
  }

  private post(action: 'login' | 'logout', body: object): Observable<void> {
    return this.http.get<{ token: string }>('/api/auth/csrf').pipe(
      switchMap(({ token }) =>
        this.http.post<void>(`/api/auth/${action}`, body, {
          headers: { 'X-Sports-CSRF': token },
        }),
      ),
    );
  }

  private endSession(expired = true): void {
    this.sessionVersion++;
    const hadSession = this.account() !== null;
    this.account.set(null);
    if (hadSession) {
      void this.router.navigate(['/login'], {
        queryParams: expired ? { expired: '1' } : {},
        replaceUrl: true,
      });
    }
  }
}
