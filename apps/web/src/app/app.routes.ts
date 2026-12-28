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
    ],
  },
  { path: '**', redirectTo: '' },
];
