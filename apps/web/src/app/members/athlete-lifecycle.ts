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
import { MembersApi, field, memberError } from './members-api';
import { statusLabel } from '../shared/spanish';

@Component({
  selector: 'app-athlete-lifecycle',
  imports: [DatePipe],
  templateUrl: './athlete-lifecycle.html',
  styleUrl: './members.css',
})
export class AthleteLifecycle {
  private readonly api = inject(MembersApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly actionStart = viewChild<ElementRef<HTMLElement>>('actionStart');
  private readonly confirmHeading = viewChild<ElementRef<HTMLElement>>('confirmHeading');
  readonly athleteId = input.required<string>();
  readonly updated = output<void>();
  protected readonly lifecycle = rxResource({
    params: () => this.athleteId(),
    stream: ({ params }) => this.api.lifecycle(params),
  });
  protected readonly loadingError = computed(() =>
    memberError(this.lifecycle.error(), 'No se pudo cargar el estado del deportista.'),
  );
  protected readonly action = signal<'suspension' | 'inactive' | 'active' | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly statusLabel = statusLabel;

  protected choose(action: 'suspension' | 'inactive' | 'active' | null): void {
    this.error.set('');
    this.notice.set('');
    this.action.set(action);
    afterNextRender(
      () => {
        if (action === 'suspension') {
          this.actionStart()?.nativeElement.focus();
        } else if (action) {
          this.confirmHeading()?.nativeElement.focus();
        } else {
          this.heading().nativeElement.focus();
        }
      },
      { injector: this.injector },
    );
  }

  protected suspend(event: Event, form: HTMLFormElement): void {
    event.preventDefault();
    const values = new FormData(form);
    this.save(
      this.api.suspend(this.athleteId(), {
        startDate: field(values, 'startDate'),
        returnDate: field(values, 'returnDate') || null,
        reason: field(values, 'reason'),
      }),
      'Suspensión guardada.',
    );
  }

  protected setStatus(status: 'active' | 'inactive'): void {
    this.save(
      this.api.setStatus(this.athleteId(), status),
      status === 'active' ? 'Deportista reactivado.' : 'Deportista desactivado.',
    );
  }

  private save<T>(request: Observable<T>, message: string): void {
    if (this.busy()) return;
    this.error.set('');
    this.busy.set(true);
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.action.set(null);
          this.notice.set(message);
          this.heading().nativeElement.focus();
          this.lifecycle.reload();
          this.updated.emit();
        },
        error: (error: unknown) =>
          this.error.set(memberError(error, 'No se pudo cambiar el estado del deportista.')),
      });
  }
}
