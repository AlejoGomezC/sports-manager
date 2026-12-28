import { Component } from '@angular/core';

@Component({
  selector: 'app-overview',
  templateUrl: './overview.html',
  styleUrl: './overview.css',
})
export class Overview {
  protected readonly collections = [
    { month: 'Jan', amount: '$12.4k', height: 69 },
    { month: 'Feb', amount: '$13.1k', height: 73 },
    { month: 'Mar', amount: '$14.6k', height: 81 },
    { month: 'Apr', amount: '$13.8k', height: 77 },
    { month: 'May', amount: '$16.8k', height: 93 },
    { month: 'Jun', amount: '$18.4k', height: 100 },
  ];
}
