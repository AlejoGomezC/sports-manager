import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, finalize } from 'rxjs';
import { BillingApi, Charge, ChargePreview, chargeStates, paymentMethods } from './billing-api';
import { CopPipe } from './cop';
import { financeError, textField } from './finances-api';
import { PaymentDialog } from './payment-dialog';

@Component({
  selector: 'app-athlete-billing',
  imports: [CopPipe, DatePipe, PaymentDialog],
  templateUrl: './athlete-billing.html',
  styleUrl: './finances.css',
})
export class AthleteBilling {
  private readonly api = inject(BillingApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly suspensionReason = viewChild<ElementRef<HTMLElement>>('suspensionReason');
  private readonly actionsHeading = viewChild.required<ElementRef<HTMLElement>>('actionsHeading');
  readonly athleteId = input.required<string>();
  readonly athleteName = input.required<string>();
  readonly initialPeriod = input('');
  readonly embedded = input(false);
  readonly updated = output<void>();

  protected readonly paymentAthlete = computed(() => ({
    id: this.athleteId(),
    name: this.athleteName(),
  }));
  protected readonly paymentOpen = signal(false);
  protected readonly manualOpen = signal(false);
  protected readonly history = rxResource({
    params: () => this.athleteId(),
    stream: ({ params }) => this.api.history(params),
  });
  protected readonly error = signal('');
  protected readonly notice = signal('');
  readonly busy = signal(false);
  protected readonly loadError = computed(() =>
    financeError(this.history.error(), 'No se pudo cargar el historial de mensualidades y pagos.'),
  );
  protected readonly preview = signal<ChargePreview | null>(null);
  protected readonly suspension = signal<Charge | null>(null);
  readonly hasPendingWork = computed(() => this.manualOpen() || this.suspension() !== null);
  protected readonly showAll = signal(false);
  protected readonly chargeStates = chargeStates;
  protected readonly paymentMethods = paymentMethods;
  protected readonly charges = computed(() =>
    this.history.hasValue()
      ? [...this.history.value().charges].sort((a, b) => b.period.localeCompare(a.period))
      : [],
  );
  protected readonly shownCharges = computed(() =>
    this.showAll() ? this.charges() : this.charges().slice(0, 3),
  );

  protected toggleManual(): void {
    this.manualOpen.update((open) => !open);
    this.preview.set(null);
    this.clearFeedback();
  }

  protected previewCharge(month: string): void {
    if (!/^\d{4}-(?:0[1-9]|1[0-2])$/.test(month)) return;
    const period = month + '-01';
    this.preview.set(null);
    this.run(this.api.preview(this.athleteId(), period), (preview) => this.preview.set(preview));
  }

  protected createCharge(event: Event, form: HTMLFormElement, preview: ChargePreview): void {
    event.preventDefault();
    const data = new FormData(form);
    const adjustment = textField(data, 'amount');
    const reason = textField(data, 'reason');
    if (
      (!adjustment && (preview.amount === null || preview.amount <= 0)) ||
      (adjustment && !reason)
    ) {
      this.error.set(
        'Ingresa el monto acordado y el motivo si necesitas ajustar el valor sugerido.',
      );
      return;
    }
    this.run(
      this.api.createCharge(
        this.athleteId(),
        preview,
        adjustment ? Number(adjustment) : null,
        adjustment ? reason : null,
      ),
      () => {
        this.preview.set(null);
        this.manualOpen.set(false);
        this.refresh('Mensualidad generada.');
        this.actionsHeading().nativeElement.focus();
      },
    );
  }

  protected startSuspension(charge: Charge): void {
    this.clearFeedback();
    this.suspension.set(charge);
    afterNextRender(() => this.suspensionReason()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  protected cancelSuspension(): void {
    this.suspension.set(null);
    this.actionsHeading().nativeElement.focus();
  }

  protected suspendCharge(event: Event, form: HTMLFormElement, charge: Charge): void {
    event.preventDefault();
    this.run(this.api.suspend(charge.id, textField(new FormData(form), 'reason')), () => {
      this.cancelSuspension();
      this.refresh('Mensualidad suspendida. Su historial se conserva.');
    });
  }

  protected hasCharge(period: string): boolean {
    return this.charges().some((charge) => charge.period === period);
  }

  protected closePayment(changed: boolean): void {
    this.paymentOpen.set(false);
    if (changed) this.refresh('Pago registrado.');
  }

  private refresh(message: string): void {
    this.notice.set(message);
    this.history.reload();
    this.updated.emit();
  }

  private clearFeedback(): void {
    this.error.set('');
    this.notice.set('');
  }

  private run<T>(request: Observable<T>, apply: (result: T) => void): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.clearFeedback();
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: apply,
        error: (error: unknown) =>
          this.error.set(financeError(error, 'No se pudo actualizar la mensualidad.')),
      });
  }
}
