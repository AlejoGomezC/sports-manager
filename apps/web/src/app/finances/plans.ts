import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Observable, finalize } from 'rxjs';
import { CopPipe } from './cop';
import { FinancesApi, Plan, Rate, financeError, rateOn, textField } from './finances-api';

type Editor = { kind: 'create' } | { kind: 'details' | 'rate'; plan: Plan };

@Component({
  selector: 'app-plans-page',
  imports: [CopPipe, DatePipe, RouterLink],
  templateUrl: './plans.html',
  styleUrl: './finances.css',
})
export class PlansPage {
  private readonly api = inject(FinancesApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly editorHeading = viewChild<ElementRef<HTMLElement>>('editorHeading');
  private readonly reviewHeading = viewChild<ElementRef<HTMLElement>>('reviewHeading');
  private readonly rateAmount = viewChild<ElementRef<HTMLInputElement>>('rateAmount');
  private readonly pageHeading = viewChild.required<ElementRef<HTMLElement>>('pageHeading');

  private readonly resource = rxResource({ stream: () => this.api.plans() });
  protected readonly today = computed(() =>
    this.resource.hasValue() ? this.resource.value().today : '',
  );
  protected readonly plans = computed(() => {
    if (!this.resource.hasValue()) return [];
    const { plans, today } = this.resource.value();
    return plans.map((plan) => ({
      plan,
      currentRate: rateOn(plan.rates, today),
      rates: [...plan.rates].sort((left, right) =>
        right.effectiveFrom.localeCompare(left.effectiveFrom),
      ),
    }));
  });
  protected readonly loading = this.resource.isLoading;
  protected readonly loadError = computed(() =>
    this.resource.error()
      ? financeError(this.resource.error(), 'No se pudieron cargar los planes.')
      : '',
  );

  protected readonly editor = signal<Editor | null>(null);
  protected readonly busy = signal(false);
  protected readonly editorError = signal('');
  protected readonly success = signal('');
  protected readonly review = signal<(Rate & { assignedAthleteCount: number }) | null>(null);
  private createId = '';

  protected openEditor(editor: Editor): void {
    if (editor.kind === 'create') this.createId = crypto.randomUUID();
    this.editor.set(editor);
    this.editorError.set('');
    this.success.set('');
    this.review.set(null);
    afterNextRender(() => this.editorHeading()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  protected closeEditor(): void {
    this.editor.set(null);
    this.review.set(null);
    this.pageHeading().nativeElement.focus();
  }

  protected reload(): void {
    this.resource.reload();
  }

  protected saveDetails(event: Event, form: HTMLFormElement, editor: Editor): void {
    event.preventDefault();
    const data = new FormData(form);
    const details = {
      name: textField(data, 'name'),
      suggestedSchedule: textField(data, 'suggestedSchedule') || null,
    };
    if (editor.kind === 'create') {
      this.save(
        this.api.createPlan({ ...details, ...this.readRate(data), id: this.createId }),
        'Plan creado.',
      );
    } else if (editor.kind === 'details') {
      this.save(
        this.api.editPlan(editor.plan, { ...details, isArchived: data.has('archive') }),
        'Plan actualizado.',
      );
    }
  }

  protected reviewRate(event: Event, form: HTMLFormElement, plan: Plan): void {
    event.preventDefault();
    const rate = this.readRate(new FormData(form));
    this.execute(this.api.rateImpact(plan.id, rate.effectiveFrom), (impact) => {
      this.review.set({ ...rate, ...impact });
      afterNextRender(() => this.reviewHeading()?.nativeElement.focus(), {
        injector: this.injector,
      });
    });
  }

  protected confirmRate(plan: Plan, rate: Rate & { assignedAthleteCount: number }): void {
    this.save(this.api.setRate(plan.id, rate, rate.assignedAthleteCount), 'Tarifa guardada.', () =>
      this.backToRate(),
    );
  }

  protected backToRate(): void {
    this.review.set(null);
    afterNextRender(() => this.rateAmount()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  private readRate(data: FormData): Rate {
    return { amount: Number(textField(data, 'amount')), effectiveFrom: textField(data, 'date') };
  }

  private save(request: Observable<Plan>, message: string, onError?: () => void): void {
    this.execute(
      request,
      () => {
        this.editor.set(null);
        this.review.set(null);
        this.success.set(message);
        this.pageHeading().nativeElement.focus();
        this.reload();
      },
      onError,
    );
  }

  private execute<T>(request: Observable<T>, done: (value: T) => void, onError?: () => void): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.editorError.set('');
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: done,
        error: (error: unknown) => {
          this.editorError.set(financeError(error, 'No se pudo completar la operación.'));
          onError?.();
        },
      });
  }
}
