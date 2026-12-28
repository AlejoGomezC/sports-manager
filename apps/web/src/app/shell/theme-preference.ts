import { DOCUMENT } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';

export type Theme = 'light' | 'dark' | 'system';

const storageKey = 'sports-manager.theme';

@Injectable({ providedIn: 'root' })
export class ThemePreference {
  private readonly document = inject(DOCUMENT);
  private readonly selected = signal<Theme>(this.readPreference());

  readonly value = this.selected.asReadonly();

  constructor() {
    this.apply(this.value());
  }

  set(value: string): void {
    const theme = this.parse(value);
    this.selected.set(theme);
    this.apply(theme);

    try {
      this.document.defaultView?.localStorage.setItem(storageKey, theme);
    } catch {
      // The selected theme still works in this tab when storage is blocked.
    }
  }

  private apply(theme: Theme): void {
    this.document.documentElement.dataset['theme'] = theme;
  }

  private readPreference(): Theme {
    try {
      return this.parse(this.document.defaultView?.localStorage.getItem(storageKey));
    } catch {
      return 'system';
    }
  }

  private parse(value: string | null | undefined): Theme {
    return value === 'light' || value === 'dark' ? value : 'system';
  }
}
