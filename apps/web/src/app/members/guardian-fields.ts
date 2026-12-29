import { Component, input } from '@angular/core';
import { GuardianInput } from './members-api';

@Component({
  selector: 'app-guardian-fields',
  templateUrl: './guardian-fields.html',
  styleUrl: './members.css',
})
export class GuardianFields {
  readonly guardian = input<GuardianInput>();
}
