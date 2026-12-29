import { Component, ElementRef, signal, viewChild } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ShellHeader } from './shell-header';
import { ShellNavigation } from './shell-navigation';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, ShellHeader, ShellNavigation],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.css',
  host: {
    '(window:resize)': 'closeWhenDesktop()',
    '(keydown.escape)': 'handleDrawerEscape($event)',
  },
})
export class AppShell {
  protected readonly navigationOpen = signal(false);

  private readonly drawer = viewChild.required<ElementRef<HTMLDialogElement>>('drawer');
  private readonly closeButton = viewChild.required<ElementRef<HTMLButtonElement>>('closeButton');
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');
  private trigger?: HTMLButtonElement;

  protected openNavigation(trigger: HTMLButtonElement): void {
    if (this.drawer().nativeElement.open) return;

    this.trigger = trigger;
    this.drawer().nativeElement.showModal();
    this.navigationOpen.set(true);
    this.closeButton().nativeElement.focus();
  }

  protected dismissNavigation(event?: Event): void {
    event?.preventDefault();
    if (!this.drawer().nativeElement.open) return;

    this.closeNavigation(this.trigger);
  }

  protected handleDrawerEscape(event: Event): void {
    if (!this.navigationOpen()) return;

    event.stopPropagation();
    this.dismissNavigation(event);
  }

  protected selectDestination(): void {
    if (this.drawer().nativeElement.open) {
      this.closeNavigation();
    } else {
      this.focusPageHeading();
    }
  }

  protected closeWhenDesktop(): void {
    if (this.navigationOpen() && !this.trigger?.getClientRects().length) {
      this.closeNavigation();
    }
  }

  protected skipNavigation(event: Event): void {
    event.preventDefault();
    this.main().nativeElement.focus();
  }

  private closeNavigation(focusTarget?: HTMLElement): void {
    this.drawer().nativeElement.close();
    this.navigationOpen.set(false);

    if (focusTarget?.getClientRects().length) {
      focusTarget.focus();
    } else {
      this.focusPageHeading();
    }
  }

  private focusPageHeading(): void {
    const main = this.main().nativeElement;
    (main.querySelector<HTMLElement>('[data-page-heading]') ?? main).focus();
  }
}
