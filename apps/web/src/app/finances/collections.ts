import { DOCUMENT, PercentPipe } from '@angular/common';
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
import { EMPTY, expand, finalize, reduce, switchMap, timer } from 'rxjs';
import { DirectoryQuery, MembersApi } from '../members/members-api';
import { AthleteBilling } from './athlete-billing';
import { BillingApi, CollectionAthlete, currentClubMonth } from './billing-api';
import { CopPipe } from './cop';
import { FinancesApi, financeError } from './finances-api';
import { PaymentDialog } from './payment-dialog';

const statusLabels = {
  paid: 'Pagado',
  pending: 'Pendiente',
  overdue: 'Vencido',
  suspended: 'Suspendido',
  missing: 'Sin mensualidad',
} as const;

const membershipLabels = {
  plan: 'Plan estándar',
  custom: 'Tarifa personalizada',
  unconfigured: 'Sin tarifa asignada',
} as const;

const defaultSearch: DirectoryQuery = {
  q: '',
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
  page: 1,
};

const pageSize = 20;

@Component({
  selector: 'app-collections-page',
  imports: [AthleteBilling, CopPipe, PaymentDialog, PercentPipe, RouterLink],
  templateUrl: './collections.html',
  styleUrls: ['./finances.css', './collections.css'],
})
export class CollectionsPage {
  private readonly api = inject(BillingApi);
  private readonly members = inject(MembersApi);
  private readonly finances = inject(FinancesApi);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly workspace = viewChild.required<ElementRef<HTMLDialogElement>>('workspace');
  private readonly workspaceTitle = viewChild<ElementRef<HTMLElement>>('workspaceTitle');
  private readonly discardMessage = viewChild<ElementRef<HTMLElement>>('discardMessage');
  private readonly searchInput = viewChild.required<ElementRef<HTMLInputElement>>('searchInput');
  protected readonly billing = viewChild(AthleteBilling);
  private opener: HTMLElement | null = null;
  private scrollRestore?: () => void;
  protected readonly month = signal(currentClubMonth());
  protected readonly period = computed(() => this.month() + '-01');
  protected readonly collection = rxResource({
    params: () => this.period(),
    stream: ({ params }) => this.api.collections(params),
  });
  protected readonly search = signal('');
  private readonly matches = rxResource({
    params: () => this.search().trim() || undefined,
    stream: ({ params }) =>
      timer(200).pipe(
        switchMap(() => this.members.directory({ ...defaultSearch, q: params })),
        expand((page) =>
          page.page * page.pageSize < page.totalMatches
            ? this.members.directory({ ...defaultSearch, q: params, page: page.page + 1 })
            : EMPTY,
        ),
        reduce((ids, page) => {
          for (const athlete of page.items) ids.add(athlete.id);
          return ids;
        }, new Set<string>()),
      ),
  });
  protected readonly state = signal('');
  protected readonly membership = signal('');
  protected readonly page = signal(1);
  protected readonly selected = signal<CollectionAthlete | null>(null);
  protected readonly selectedMembership = rxResource({
    params: () => this.selected()?.athleteId,
    stream: ({ params }) => this.finances.membership(params),
  });
  protected readonly paymentOpen = signal(false);
  protected readonly discardOpen = signal(false);
  protected readonly notice = signal('');
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly loadError = computed(() =>
    financeError(this.collection.error(), 'No pudimos consultar las mensualidades del período.'),
  );
  protected readonly statusLabels = statusLabels;
  protected readonly membershipLabels = membershipLabels;
  protected readonly searchPending = this.matches.isLoading;
  protected readonly searchFailed = computed(() => !!this.matches.error());
  protected readonly progress = computed(() => {
    if (!this.collection.hasValue()) return null;
    const { expected, collected } = this.collection.value();
    return expected > 0 ? collected / expected : null;
  });
  protected readonly rows = computed(() => {
    if (!this.collection.hasValue()) return [];
    const searching = this.search().trim() !== '';
    if (searching && !this.matches.hasValue()) return [];
    const ids = searching ? this.matches.value() : null;
    return this.collection.value().athletes.filter((row) => {
      const status = row.charge?.state ?? 'missing';
      return (
        (!ids || ids.has(row.athleteId)) &&
        (!this.state() || status === this.state()) &&
        (!this.membership() || row.membershipKind === this.membership())
      );
    });
  });
  protected readonly pageCount = computed(() =>
    Math.max(1, Math.ceil(this.rows().length / pageSize)),
  );
  protected readonly currentPage = computed(() => Math.min(this.page(), this.pageCount()));
  protected readonly visibleRows = computed(() => {
    const start = (this.currentPage() - 1) * pageSize;
    return this.rows()
      .slice(start, start + pageSize)
      .map((athlete) => {
        const status = athlete.charge?.state ?? 'missing';
        return {
          athlete,
          status,
          label: statusLabels[status],
          membership: athlete.membershipName ?? membershipLabels[athlete.membershipKind],
        };
      });
  });

  constructor() {
    this.destroyRef.onDestroy(() => this.scrollRestore?.());
  }

  protected changeMonth(value: string): void {
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(value)) return;
    this.month.set(value);
    this.notice.set('');
    this.error.set('');
    this.page.set(1);
  }

  protected setFilter(filter: 'search' | 'state' | 'membership', value: string): void {
    this[filter].set(value);
    this.page.set(1);
  }

  protected retrySearch(): void {
    this.matches.reload();
  }

  protected openPayment(opener: HTMLElement): void {
    this.opener = opener;
    this.paymentOpen.set(true);
  }

  protected closePayment(changed: boolean): void {
    this.paymentOpen.set(false);
    if (changed) this.paymentRegistered();
    this.restoreFocus();
  }

  protected paymentRegistered(): void {
    this.notice.set('Pago registrado correctamente.');
    this.collection.reload();
  }

  protected openBilling(athlete: CollectionAthlete, opener: HTMLElement): void {
    const dialog = this.workspace().nativeElement;
    this.opener = opener;
    this.selected.set(athlete);
    const root = this.document.documentElement;
    const previousOverflow = root.style.overflow;
    root.style.overflow = 'hidden';
    this.scrollRestore = () => {
      root.style.overflow = previousOverflow;
    };
    afterNextRender(
      () => {
        dialog.showModal();
        this.workspaceTitle()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  protected requestBillingDismiss(event?: Event): void {
    event?.preventDefault();
    if (this.billing()?.busy()) return;
    if (this.billing()?.hasPendingWork()) {
      this.discardOpen.set(true);
      afterNextRender(() => this.discardMessage()?.nativeElement.focus(), {
        injector: this.injector,
      });
      return;
    }
    this.closeBilling();
  }

  protected keepEditing(): void {
    this.discardOpen.set(false);
    this.workspaceTitle()?.nativeElement.focus();
  }

  protected closeBilling(): void {
    this.workspace().nativeElement.close();
    this.scrollRestore?.();
    this.scrollRestore = undefined;
    this.discardOpen.set(false);
    this.selected.set(null);
    this.restoreFocus();
  }

  protected generate(actions: HTMLDetailsElement): void {
    this.busy.set(true);
    this.notice.set('');
    this.error.set('');
    this.api
      .generate(this.period())
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ created }) => {
          const count = new Intl.NumberFormat('es-CO').format(created);
          const generated =
            created === 1 ? 'Se generó una mensualidad.' : `Se generaron ${count} mensualidades.`;
          this.notice.set(
            created > 0 ? generated : 'No se generaron mensualidades para este período.',
          );
          actions.open = false;
          actions.querySelector('summary')?.focus();
          this.collection.reload();
        },
        error: (error: unknown) =>
          this.error.set(financeError(error, 'No pudimos generar las mensualidades pendientes.')),
      });
  }

  private restoreFocus(): void {
    const opener = this.opener;
    this.opener = null;
    afterNextRender(
      () => {
        const target = opener?.isConnected ? opener : this.searchInput().nativeElement;
        target.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }
}
