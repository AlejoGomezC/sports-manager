import { NgTemplateOutlet } from '@angular/common';
import { Component, inject, input, output, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { finalize } from 'rxjs';
import { AdministratorAuth } from '../auth/administrator-auth';
import { ThemePreference } from './theme-preference';

interface Destination {
  readonly label: string;
  readonly icon: string;
  readonly path?: string;
  readonly featured?: boolean;
}

const destinations: readonly Destination[] = [
  { label: 'Resumen', icon: 'M3 3h7v7H3zm11 0h7v7h-7zM3 14h7v7H3zm11 0h7v7h-7z', path: '/' },
  { label: 'Finanzas', icon: 'M3 5h18v14H3zm0 5h18M7 15h4', path: '/finances', featured: true },
  {
    label: 'Deportistas',
    path: '/members',
    icon: 'M16 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2m18 0v-2a4 4 0 0 0-3-4M14 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0zm3-4a4 4 0 0 1 0 8',
  },
  { label: 'Asistencia', icon: 'M6 2v4m12-4v4M3 9h18M3 5h18v16H3zm5 10 3 3 5-5' },
  {
    label: 'Competiciones',
    icon: 'M8 4h8v6a4 4 0 0 1-8 0zm0 2H4v2a4 4 0 0 0 4 4m8-6h4v2a4 4 0 0 1-4 4m-4 2v6m-4 0h8',
  },
];

@Component({
  selector: 'app-shell-navigation',
  imports: [NgTemplateOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell-navigation.html',
  styleUrl: './shell-navigation.css',
})
export class ShellNavigation {
  protected readonly auth = inject(AdministratorAuth);
  protected readonly signingOut = signal(false);
  protected readonly signOutError = signal(false);
  protected readonly theme = inject(ThemePreference);
  protected readonly destinations = destinations;
  protected readonly settings = {
    label: 'Configuración',
    icon: 'M4 7h7m4 0h5M4 17h4m4 0h8m-5-10a2 2 0 1 1-4 0 2 2 0 0 1 4 0zm-3 10a2 2 0 1 1-4 0 2 2 0 0 1 4 0z',
  };
  protected readonly themeOptions = [
    {
      value: 'light',
      label: 'Claro',
      icon: 'M12 3v2m0 14v2M3 12h2m14 0h2M5.6 5.6 7 7m10 10 1.4 1.4m0-12.8L17 7M7 17l-1.4 1.4M16 12a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
    },
    { value: 'dark', label: 'Oscuro', icon: 'M20.8 14.4A9 9 0 0 1 9.6 3.2 9 9 0 1 0 20.8 14.4Z' },
    {
      value: 'system',
      label: 'Sistema',
      icon: 'M4 4h16v12H4zM12 16v4m-4 0h8',
    },
  ] as const;
  readonly themeGroup = input.required<string>();
  readonly destinationSelected = output<void>();

  protected signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    this.signOutError.set(false);
    this.auth
      .signOut()
      .pipe(finalize(() => this.signingOut.set(false)))
      .subscribe({ error: () => this.signOutError.set(true) });
  }

  protected selectDestination(event: MouseEvent): void {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey)
      return;

    this.destinationSelected.emit();
  }
}
