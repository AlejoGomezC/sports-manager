import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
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
import { Observable, finalize, switchMap, timer } from 'rxjs';
import { MembersApi, memberError } from '../members/members-api';
import {
  BillingApi,
  PaymentCharge,
  PaymentMethod,
  PaymentRequest,
  chargeStates,
  paymentMethods,
} from './billing-api';
import { CopPipe } from './cop';
import { FinancesApi, financeError } from './finances-api';

export interface PaymentAthlete {
  id: string;
  name: string;
}

const maxPaymentCents = 99_999_999_999_999;
const amountFormatter = new Intl.NumberFormat('es-CO', { maximumFractionDigits: 2 });
const methods = Object.keys(paymentMethods) as PaymentMethod[];

function parsePesos(value: string): number | null {
  const text = value.trim();
  if (!/^(?:\d+|\d{1,3}(?:\.\d{3})+)(?:,\d{1,2})?$/.test(text)) return null;
  const [whole, fraction = ''] = text.replaceAll('.', '').split(',');
  const cents = Number(whole) * 100 + Number(fraction.padEnd(2, '0'));
  return cents <= maxPaymentCents ? cents : null;
}

@Component({
  selector: 'app-payment-dialog',
  imports: [CopPipe, DatePipe],
  templateUrl: './payment-dialog.html',
  styleUrls: ['./finances.css', './payment-dialog.css'],
})
export class PaymentDialog {
  private readonly api = inject(BillingApi);
  private readonly members = inject(MembersApi);
  private readonly finances = inject(FinancesApi);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly formHeading = viewChild<ElementRef<HTMLElement>>('formHeading');
  private readonly reviewHeading = viewChild<ElementRef<HTMLElement>>('reviewHeading');
  private readonly discardButton = viewChild<ElementRef<HTMLButtonElement>>('discardButton');
  private readonly selected = signal<PaymentAthlete | null>(null);
  private reviewedAttempt: PaymentRequest | null = null;

  readonly athlete = input<PaymentAthlete>();
  readonly initialPeriod = input('');
  readonly closed = output<boolean>();

  protected readonly person = computed(() => this.athlete() ?? this.selected());
  protected readonly query = signal('');
  protected readonly resultPage = signal(1);
  protected readonly search = rxResource({
    params: () => (this.person() ? undefined : { q: this.query().trim(), page: this.resultPage() }),
    stream: ({ params }) =>
      timer(params.q ? 220 : 0).pipe(
        switchMap(() =>
          this.members.directory({
            ...params,
            status: '',
            age: '',
            documentType: '',
            enrolledFrom: '',
            enrolledTo: '',
            schedule: '',
            days: [],
            trainingFrom: '',
            trainingTo: '',
            sort: 'name',
          }),
        ),
      ),
  });
  protected readonly searchError = computed(() =>
    memberError(this.search.error(), 'No se pudo buscar en el directorio.'),
  );
  protected readonly history = rxResource({
    params: () => this.person()?.id,
    stream: ({ params }) => this.api.history(params),
  });
  protected readonly membership = rxResource({
    params: () => this.person()?.id,
    stream: ({ params }) => this.finances.membership(params),
  });
  protected readonly membershipLabel = computed(() => {
    const current = this.membership.hasValue() ? this.membership.value().current : null;
    return (
      current?.planName ??
      (current?.kind === 'custom' ? 'Tarifa personalizada' : 'Sin tarifa asignada')
    );
  });
  protected readonly currentCharge = computed(() => {
    if (!this.history.hasValue()) return [];
    return this.history
      .value()
      .charges.filter(({ state }) => state === 'pending' || state === 'overdue')
      .sort((a, b) => b.period.localeCompare(a.period));
  });
  protected readonly selections = signal<PaymentCharge[]>([]);
  protected readonly additionalSelections = computed(() => {
    const existing = new Set(this.currentCharge().map(({ period }) => period));
    return this.selections().filter(({ period }) => !existing.has(period));
  });
  protected readonly totalCents = computed(() =>
    this.selections().reduce((sum, entry) => sum + Math.round(entry.amount * 100), 0),
  );
  protected readonly received = signal('');
  protected readonly receivedCents = computed(() => parsePesos(this.received()));
  protected readonly difference = computed(() => {
    const received = this.receivedCents();
    return received === null ? null : (received - this.totalCents()) / 100;
  });
  protected readonly date = signal('');
  protected readonly method = signal<PaymentMethod | ''>('');
  protected readonly confirmation = signal<PaymentRequest | null>(null);
  protected readonly canReview = computed(
    () =>
      this.totalCents() > 0 &&
      this.totalCents() <= maxPaymentCents &&
      this.receivedCents() === this.totalCents() &&
      Boolean(this.method()),
  );
  protected readonly additionalMonth = computed(() => {
    if (!this.history.hasValue()) return '';
    const month = this.history.value().today.slice(0, 7);
    const initial = this.initialPeriod().slice(0, 7);
    return initial > month ? initial : month;
  });
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly discard = signal<'close' | 'athlete' | null>(null);
  protected readonly dispute = signal(false);
  protected readonly methods = methods;
  protected readonly paymentMethods = paymentMethods;
  protected readonly chargeStates = chargeStates;

  constructor() {
    afterNextRender(() => {
      const dialog = this.dialog().nativeElement;
      const root = dialog.ownerDocument.documentElement;
      const opener = dialog.ownerDocument.activeElement;
      const overflow = root.style.overflow;
      root.style.overflow = 'hidden';
      dialog.showModal();
      this.heading().nativeElement.focus();

      this.destroyRef.onDestroy(() => {
        if (dialog.open) dialog.close();
        root.style.overflow = overflow;
        if (opener instanceof HTMLElement && opener.isConnected)
          opener.focus({ preventScroll: true });
      });
    });
  }

  protected changeQuery(value: string): void {
    this.query.set(value);
    this.resultPage.set(1);
  }

  protected selectAthlete(athlete: PaymentAthlete): void {
    this.selected.set(athlete);
    afterNextRender(() => this.formHeading()?.nativeElement.focus(), { injector: this.injector });
  }

  protected requestDismiss(target: 'close' | 'athlete'): void {
    if (this.busy()) return;
    if (this.discard()) {
      this.keepEditing();
      return;
    }
    if (this.hasDraft()) {
      this.discard.set(target);
      afterNextRender(() => this.discardButton()?.nativeElement.focus(), {
        injector: this.injector,
      });
    } else {
      this.dismiss(target);
    }
  }

  protected dismissWithKeyboard(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.requestDismiss('close');
  }

  protected keepEditing(): void {
    this.discard.set(null);
    afterNextRender(
      () => (this.reviewHeading() ?? this.formHeading() ?? this.heading()).nativeElement.focus(),
      {
        injector: this.injector,
      },
    );
  }

  protected dismiss(target: 'close' | 'athlete'): void {
    if (target === 'close') {
      this.dialog().nativeElement.close();
      this.closed.emit(false);
      return;
    }
    this.discard.set(null);
    this.resetPeriods();
    this.selected.set(null);
    this.received.set('');
    this.date.set('');
    this.method.set('');
    this.heading().nativeElement.focus();
  }

  protected isSelected(period: string): boolean {
    return this.selections().some((entry) => entry.period === period);
  }

  protected toggle(item: PaymentCharge, selected: boolean): void {
    if (selected === this.isSelected(item.period)) return;
    this.selections.update((items) =>
      selected
        ? [...items, item].sort((a, b) => a.period.localeCompare(b.period))
        : items.filter(({ period }) => period !== item.period),
    );
  }

  protected addMonth(month: string, today: string): void {
    if (!/^\d{4}-(?:0[1-9]|1[0-2])$/.test(month) || month < today.slice(0, 7)) {
      this.error.set(
        'Elige el mes actual o un mes futuro. Selecciona las mensualidades anteriores en la lista.',
      );
      return;
    }
    const athlete = this.person();
    const period = month + '-01';
    if (!athlete || this.isSelected(period)) return;
    if (this.history.value()?.charges.some((charge) => charge.period === period)) {
      this.error.set(
        'Ese mes ya tiene una mensualidad. Si está pendiente, puedes seleccionarla arriba.',
      );
      return;
    }
    this.run(this.api.preview(athlete.id, period), (preview) => {
      if (preview.amount === null || preview.amount <= 0 || preview.issue) {
        this.error.set(
          'No se puede agregar ese mes. Revisa la membresía, el estado del deportista o el valor del primer mes en «Ver mensualidades».',
        );
        return;
      }
      const { amount, dueDate } = preview;
      this.toggle({ period, amount, dueDate }, true);
    });
  }

  protected setMethod(value: string): void {
    this.method.set(methods.find((method) => method === value) ?? '');
  }

  protected useTotal(): void {
    this.received.set(amountFormatter.format(this.totalCents() / 100));
  }

  protected review(event: Event, today: string): void {
    event.preventDefault();
    const method = this.method();
    const transactionDate = this.date() || today;
    if (!this.canReview() || !method || this.busy() || transactionDate > today) return;

    const items = this.selections().map(({ amount, period, dueDate }) => ({
      amount,
      period,
      dueDate,
    }));
    const request = {
      id: this.reviewedAttempt?.id ?? crypto.randomUUID(),
      amount: this.totalCents() / 100,
      method,
      transactionDate,
      periods: items.map(({ period }) => period),
      expectedCharges: items,
    };
    if (this.reviewedAttempt && JSON.stringify(this.reviewedAttempt) !== JSON.stringify(request)) {
      request.id = crypto.randomUUID();
    }
    this.reviewedAttempt = request;
    this.confirmation.set(request);
    this.error.set('');
    afterNextRender(() => this.reviewHeading()?.nativeElement.focus(), { injector: this.injector });
  }

  protected revise(): void {
    this.confirmation.set(null);
    this.error.set('');
    afterNextRender(() => this.formHeading()?.nativeElement.focus(), { injector: this.injector });
  }

  protected confirm(athlete: PaymentAthlete, payment: PaymentRequest): void {
    this.run(
      this.api.pay(athlete.id, payment),
      () => {
        this.dialog().nativeElement.close();
        this.closed.emit(true);
      },
      (error) => {
        if (error instanceof HttpErrorResponse && error.status === 409) {
          this.dispute.set(true);
          this.error.set(
            'No se registró el pago con esta selección. Revisa el estado y los valores vigentes de las mensualidades antes de confirmar nuevamente.',
          );
        } else {
          this.error.set(
            financeError(
              error,
              'No se pudo verificar el registro. Vuelve a confirmar para reintentar el mismo pago.',
            ),
          );
        }
      },
    );
  }

  protected reloadTerms(): void {
    this.resetPeriods();
    this.history.reload();
    this.membership.reload();
    afterNextRender(() => this.formHeading()?.nativeElement.focus(), { injector: this.injector });
  }

  private resetPeriods(): void {
    this.dispute.set(false);
    this.error.set('');
    this.confirmation.set(null);
    this.selections.set([]);
    this.reviewedAttempt = null;
  }

  private hasDraft(): boolean {
    return Boolean(
      this.selections().length || this.received().trim() || this.method() || this.date(),
    );
  }

  private run<T>(
    request: Observable<T>,
    success: (result: T) => void,
    failed = (error: unknown) =>
      this.error.set(financeError(error, 'No se pudo continuar con el pago.')),
  ): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({ next: success, error: failed });
  }
}
