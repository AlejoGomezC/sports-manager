import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ThemePreference } from './shell/theme-preference';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
})
export class App {
  constructor() {
    inject(ThemePreference);
  }
}
