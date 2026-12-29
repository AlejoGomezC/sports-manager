import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { MembersApi } from './members-api';

@Component({
  selector: 'app-members-index',
  imports: [RouterLink],
  templateUrl: './members-index.html',
  styleUrl: './members.css',
})
export class MembersIndex {
  private readonly api = inject(MembersApi);
  protected readonly athletes = rxResource({ stream: () => this.api.athletes() });
}
