import { Component } from '@angular/core';

@Component({
  selector: 'app-overview',
  templateUrl: './overview.html',
  styleUrl: './overview.css',
})
export class Overview {
  protected readonly collections = [
    { month: 'Ene', amount: '$12.400', height: 69 },
    { month: 'Feb', amount: '$13.100', height: 73 },
    { month: 'Mar', amount: '$14.600', height: 81 },
    { month: 'Abr', amount: '$13.800', height: 77 },
    { month: 'May', amount: '$16.800', height: 93 },
    { month: 'Jun', amount: '$18.400', height: 100 },
  ];
}
