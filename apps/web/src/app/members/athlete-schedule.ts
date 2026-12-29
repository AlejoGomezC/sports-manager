import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  input,
  signal,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import {
  MembersApi,
  TrainingSlot,
  field,
  memberError,
  scheduleLabel,
  trainingDays,
  trainingDuration,
} from './members-api';

interface SlotDraft extends TrainingSlot {
  key: number;
}

@Component({
  selector: 'app-athlete-schedule',
  templateUrl: './athlete-schedule.html',
  styleUrl: './members.css',
})
export class AthleteSchedule {
  private readonly api = inject(MembersApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private nextKey = 0;
  readonly athleteId = input.required<string>();
  protected readonly days = trainingDays;
  protected readonly classificationLabel = scheduleLabel;
  protected readonly duration = trainingDuration;
  protected readonly schedule = rxResource({
    params: () => this.athleteId(),
    stream: ({ params }) => this.api.schedule(params),
  });
  protected readonly drafts = signal<SlotDraft[] | null>(null);
  protected readonly pending = signal(false);
  protected readonly error = signal('');
  protected readonly saved = signal(false);

  protected dayName(value: number): string {
    return this.days.find((day) => day.value === value)?.label ?? '';
  }

  protected edit(): void {
    if (!this.schedule.hasValue()) return;
    this.error.set('');
    this.saved.set(false);
    this.drafts.set(this.schedule.value().slots.map((slot) => ({ ...slot, key: this.nextKey++ })));
    this.focusAfterRender('[data-schedule-day], [data-add-slot]');
  }

  protected add(): void {
    const key = this.nextKey++;
    this.drafts.update((slots) => [...(slots ?? []), { key, day: 1, start: '', end: '' }]);
    this.focusAfterRender('#slot-day-' + key);
  }

  protected remove(key: number): void {
    this.drafts.update((slots) => slots?.filter((slot) => slot.key !== key) ?? []);
    this.focusAfterRender('[data-add-slot]');
  }

  protected setEnd(key: number, midnight: boolean): void {
    this.drafts.update(
      (slots) =>
        slots?.map((slot) =>
          slot.key === key ? { ...slot, end: midnight ? '24:00' : '' } : slot,
        ) ?? [],
    );
  }

  protected cancel(): void {
    this.error.set('');
    this.drafts.set(null);
    this.focusAfterRender('[data-edit-schedule]');
  }

  protected save(event: SubmitEvent, form: HTMLFormElement): void {
    event.preventDefault();
    if (this.pending()) return;
    this.error.set('');
    const values = new FormData(form);
    const slots = (this.drafts() ?? []).map(({ key }) => ({
      day: Number(field(values, 'day-' + key)),
      start: field(values, 'start-' + key),
      end: values.has('midnight-' + key) ? '24:00' : field(values, 'end-' + key),
    }));
    this.pending.set(true);
    this.api
      .saveSchedule(this.athleteId(), slots)
      .pipe(
        finalize(() => this.pending.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (schedule) => {
          this.schedule.set(schedule);
          this.drafts.set(null);
          this.saved.set(true);
          this.focusAfterRender('[data-edit-schedule]');
        },
        error: (error: unknown) =>
          this.error.set(memberError(error, 'The schedule could not be saved.')),
      });
  }

  private focusAfterRender(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), {
      injector: this.injector,
    });
  }
}
