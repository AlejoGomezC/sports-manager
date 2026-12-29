import { CurrencyPipe, DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { FinancesApi, MembershipInput, financeError, rateOn, textField } from './finances-api';

@Component({
  selector: 'app-athlete-membership',
  imports: [CurrencyPipe, DatePipe],
  templateUrl: './athlete-membership.html',
  styleUrl: './finances.css',
})
export class AthleteMembership {
  private readonly api = inject(FinancesApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly changeHeading = viewChild<ElementRef<HTMLElement>>('changeHeading');
  private readonly editButton = viewChild<ElementRef<HTMLButtonElement>>('editButton');
  readonly athleteId = input.required<string>();
  protected readonly membership = rxResource({
    params: () => this.athleteId(),
    stream: ({ params }) => this.api.membership(params),
  });
  protected readonly editing = signal(false);
  protected readonly plans = rxResource({
    params: () => (this.editing() ? true : undefined),
    stream: () => this.api.plans(),
  });
  protected readonly planOptions = computed(() =>
    this.plans.hasValue() ? this.plans.value().plans.filter((plan) => !plan.isArchived) : [],
  );
  protected readonly error = signal('');
  protected readonly success = signal('');
  protected readonly busy = signal(false);
  protected readonly kind = signal('plan');
  protected readonly selectedPlan = signal('');
  protected readonly selectedDate = signal('');
  protected readonly selectedRate = computed(() => {
    const plan = this.planOptions().find(({ id }) => id === this.selectedPlan());
    return plan ? rateOn(plan.rates, this.selectedDate()) : undefined;
  });
  protected readonly loadError = computed(() =>
    financeError(this.membership.error(), 'Financial membership could not be loaded.'),
  );
  protected readonly plansError = computed(() =>
    financeError(this.plans.error(), 'Membership plans could not be loaded.'),
  );
  protected readonly assignmentHistory = computed(() =>
    this.membership.hasValue()
      ? [...this.membership.value().changes].sort((left, right) =>
          right.effectiveFrom.localeCompare(left.effectiveFrom),
        )
      : [],
  );

  protected openEditor(today: string): void {
    this.kind.set('plan');
    this.selectedPlan.set('');
    this.selectedDate.set(today);
    this.error.set('');
    this.success.set('');
    this.editing.set(true);
    afterNextRender(() => this.changeHeading()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  protected closeEditor(): void {
    this.editing.set(false);
    this.error.set('');
    afterNextRender(() => this.editButton()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  protected save(event: Event, form: HTMLFormElement): void {
    event.preventDefault();
    if (this.busy()) return;
    const id = this.athleteId();
    const data = new FormData(form);
    const input = this.readMembership(data);
    this.busy.set(true);
    this.error.set('');
    this.api
      .setMembership(id, this.selectedDate(), input)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (membership) => {
          if (id !== this.athleteId()) return;
          this.membership.set(membership);
          this.success.set('Financial membership saved.');
          this.closeEditor();
        },
        error: (error: unknown) => {
          if (id === this.athleteId()) {
            this.error.set(financeError(error, 'Financial membership could not be saved.'));
          }
        },
      });
  }

  private readMembership(data: FormData): MembershipInput {
    switch (this.kind()) {
      case 'plan':
        return { kind: 'plan', planId: this.selectedPlan() };
      case 'custom':
        return { kind: 'custom', amount: Number(textField(data, 'amount')) };
      default:
        return { kind: 'unconfigured' };
    }
  }
}
