import { Routes } from '@angular/router';
import { AppShell } from './shell/app-shell';
import { Overview } from './shell/overview';

export const routes: Routes = [
  {
    path: '',
    component: AppShell,
    children: [
      { path: '', pathMatch: 'full', component: Overview, title: 'Overview | Sports Manager' },
    ],
  },
];
