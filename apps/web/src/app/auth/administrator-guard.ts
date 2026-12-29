import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { AdministratorAuth } from './administrator-auth';

export const requireAdministrator: CanActivateFn = () => {
  const router = inject(Router);
  return inject(AdministratorAuth)
    .refresh()
    .pipe(
      map((session) => (session ? true : router.createUrlTree(['/login']))),
      catchError(() => of(router.createUrlTree(['/login'], { queryParams: { unavailable: '1' } }))),
    );
};

export const redirectAdministrator: CanActivateFn = () => {
  const router = inject(Router);
  return inject(AdministratorAuth)
    .refresh()
    .pipe(
      map((session) => (session ? router.createUrlTree(['/']) : true)),
      catchError(() => of(true)),
    );
};
