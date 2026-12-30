import { Routes } from '@angular/router';
import { redirectAdministrator, requireAdministrator } from './auth/administrator-guard';
import { Login } from './auth/login';
import { AppShell } from './shell/app-shell';
import { Overview } from './shell/overview';

export const routes: Routes = [
  {
    path: 'login',
    component: Login,
    canActivate: [redirectAdministrator],
    title: 'Iniciar sesión | Sports Manager',
  },
  {
    path: '',
    component: AppShell,
    canActivateChild: [requireAdministrator],
    children: [
      { path: '', pathMatch: 'full', component: Overview, title: 'Resumen | Sports Manager' },
      {
        path: 'finances',
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'collections' },
          {
            path: 'collections',
            loadComponent: () =>
              import('./finances/collections').then((module) => module.CollectionsPage),
            title: 'Recaudos | Sports Manager',
          },
          {
            path: 'plans',
            loadComponent: () => import('./finances/plans').then((module) => module.PlansPage),
            title: 'Planes | Sports Manager',
          },
        ],
      },
      {
        path: 'members',
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./members/members-index').then((module) => module.MembersIndex),
            title: 'Deportistas | Sports Manager',
          },
          {
            path: 'new',
            loadComponent: () =>
              import('./members/athlete-form').then((module) => module.AthleteForm),
            title: 'Registrar deportista | Sports Manager',
          },
          {
            path: ':id/edit',
            loadComponent: () =>
              import('./members/athlete-form').then((module) => module.AthleteForm),
            title: 'Editar deportista | Sports Manager',
          },
          {
            path: ':id/contacts/:contactId/edit',
            loadComponent: () =>
              import('./members/contact-form').then((module) => module.ContactForm),
            title: 'Editar contacto relacionado | Sports Manager',
          },
          {
            path: ':id',
            loadComponent: () =>
              import('./members/athlete-profile').then((module) => module.AthleteProfilePage),
            title: 'Perfil del deportista | Sports Manager',
          },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
