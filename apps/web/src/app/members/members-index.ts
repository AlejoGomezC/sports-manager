import { DatePipe, DecimalPipe } from '@angular/common';
import { statusLabel } from '../shared/spanish';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import {
  DirectoryAthlete,
  DirectoryQuery,
  MembersApi,
  documentTypes,
  field,
  memberError,
  scheduleLabel,
  scheduleOptions,
  trainingDays,
  trainingDuration,
} from './members-api';

const initialQuery: DirectoryQuery = {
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

@Component({
  selector: 'app-members-index',
  imports: [DatePipe, DecimalPipe, RouterLink],
  templateUrl: './members-index.html',
  styleUrls: ['./members.css', './members-table.css'],
})
export class MembersIndex {
  private readonly api = inject(MembersApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly query = signal(initialQuery);
  protected readonly noSchedule = signal(false);
  protected readonly documentTypes = documentTypes;
  protected readonly scheduleOptions = scheduleOptions;
  protected readonly trainingDays = trainingDays;
  protected readonly labelForSchedule = scheduleLabel;
  protected readonly statusLabel = statusLabel;
  protected readonly duration = trainingDuration;
  protected readonly pending = signal<string | null>(null);
  protected readonly updateMessage = signal('');
  protected readonly updateError = signal('');
  protected readonly filterError = signal('');
  protected readonly directory = rxResource({
    params: () => this.query(),
    stream: ({ params }) => this.api.directory(params),
  });
  protected readonly counts = computed(() => {
    if (!this.directory.hasValue()) return [];
    const { total, active, inactive, suspended, under18 } = this.directory.value().counts;
    return [
      { label: 'Total de deportistas', value: total },
      { label: 'Activos', value: active },
      { label: 'Suspendidos', value: suspended },
      { label: 'Inactivos', value: inactive },
      { label: 'Menores de 18', value: under18 },
    ];
  });
  protected readonly totalPages = computed(() => {
    if (!this.directory.hasValue()) return 1;
    const { totalMatches, pageSize } = this.directory.value();
    return Math.max(1, Math.ceil(totalMatches / pageSize));
  });

  protected search(event: SubmitEvent, form: HTMLFormElement): void {
    event.preventDefault();
    const values = new FormData(form);
    const enrolledFrom = field(values, 'enrolledFrom');
    const enrolledTo = field(values, 'enrolledTo');
    const trainingFrom = field(values, 'trainingFrom');
    const trainingTo = field(values, 'trainingTo');
    if (
      (enrolledFrom && enrolledTo && enrolledFrom > enrolledTo) ||
      (trainingFrom && trainingTo && trainingFrom >= trainingTo)
    ) {
      this.filterError.set('Verifica que el final de cada intervalo sea posterior al inicio.');
      return;
    }

    this.filterError.set('');
    this.query.set({
      q: field(values, 'q'),
      status: field(values, 'status'),
      age: field(values, 'age'),
      documentType: field(values, 'documentType'),
      enrolledFrom,
      enrolledTo,
      schedule: field(values, 'schedule'),
      days: values.getAll('days').map(Number),
      trainingFrom,
      trainingTo,
      sort: field(values, 'sort'),
      page: 1,
    });
  }

  protected reset(form: HTMLFormElement): void {
    form.reset();
    this.noSchedule.set(false);
    this.filterError.set('');
    this.query.set(initialQuery);
  }

  protected setPage(page: number): void {
    if (page > 0 && page <= this.totalPages()) this.query.update((query) => ({ ...query, page }));
  }

  protected toggleStatus(athlete: DirectoryAthlete): void {
    if (this.pending()) return;
    const status = athlete.status === 'active' ? 'inactive' : 'active';
    this.pending.set(athlete.id);
    this.updateMessage.set('');
    this.updateError.set('');
    this.api
      .setStatus(athlete.id, status)
      .pipe(
        finalize(() => this.pending.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.updateMessage.set(
            status === 'active' ? 'Deportista reactivado.' : 'Deportista desactivado.',
          );
          this.directory.reload();
        },
        error: (error: unknown) =>
          this.updateError.set(
            memberError(error, 'No se pudo actualizar el estado del deportista.'),
          ),
      });
  }
}
