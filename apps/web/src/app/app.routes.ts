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
    title: 'Sign in | Sports Manager',
  },
  {
    path: '',
    component: AppShell,
    canActivateChild: [requireAdministrator],
    children: [
      { path: '', pathMatch: 'full', component: Overview, title: 'Overview | Sports Manager' },
      {
        path: 'finances',
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'plans' },
          {
            path: 'plans',
            loadComponent: () => import('./finances/plans').then((module) => module.PlansPage),
            title: 'Membership plans | Sports Manager',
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
            title: 'Members | Sports Manager',
          },
          {
            path: 'new',
            loadComponent: () =>
              import('./members/athlete-form').then((module) => module.AthleteForm),
            title: 'Register athlete | Sports Manager',
          },
          {
            path: ':id/edit',
            loadComponent: () =>
              import('./members/athlete-form').then((module) => module.AthleteForm),
            title: 'Edit athlete | Sports Manager',
          },
          {
            path: ':id/contacts/:contactId/edit',
            loadComponent: () =>
              import('./members/contact-form').then((module) => module.ContactForm),
            title: 'Edit related contact | Sports Manager',
          },
          {
            path: ':id',
            loadComponent: () =>
              import('./members/athlete-profile').then((module) => module.AthleteProfilePage),
            title: 'Athlete profile | Sports Manager',
          },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
