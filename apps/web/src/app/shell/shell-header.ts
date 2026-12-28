import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-shell-header',
  templateUrl: './shell-header.html',
  styles: `
    .workspace-header {
      display: flex;
      align-items: center;
      padding: 0.25rem var(--app-space-compact);
      border: 1px solid var(--app-edge);
      border-radius: var(--app-radius-overlay);
      background: var(--app-panel-inset);
      box-shadow: var(--app-shadow-panel);
    }

    .menu-trigger {
      min-width: var(--app-touch-target);
      min-height: var(--app-touch-target);
    }

    @media (min-width: 56rem) {
      :host {
        display: none;
      }
    }
  `,
})
export class ShellHeader {
  readonly navigationOpen = input.required<boolean>();
  readonly menuRequested = output<HTMLButtonElement>();
}
