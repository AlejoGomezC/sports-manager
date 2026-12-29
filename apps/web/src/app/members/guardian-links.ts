import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  model,
  signal,
  viewChild,
} from '@angular/core';
import { GuardianFields } from './guardian-fields';
import {
  Guardian,
  GuardianInput,
  GuardianLink,
  GuardianLinkInput,
  field,
  guardianFields,
} from './members-api';

export interface GuardianDraft {
  key: string;
  person: GuardianInput;
  existing: boolean;
  relationship: string;
  isPrimaryContact: boolean;
  isResponsibleForPayment: boolean;
}

export function existingGuardianDraft(link: GuardianLink): GuardianDraft {
  return { ...link, key: link.guardian.id, person: link.guardian, existing: true };
}

export function guardianLinkInput(link: GuardianDraft): GuardianLinkInput {
  const attributes = {
    relationship: link.relationship.trim(),
    isPrimaryContact: link.isPrimaryContact,
    isResponsibleForPayment: link.isResponsibleForPayment,
  };
  return link.existing
    ? { ...attributes, guardianId: link.key }
    : { ...attributes, guardian: link.person };
}

@Component({
  selector: 'app-guardian-links',
  imports: [GuardianFields],
  templateUrl: './guardian-links.html',
  styleUrl: './members.css',
})
export class GuardianLinks {
  readonly links = model.required<GuardianDraft[]>();
  readonly choices = input.required<Guardian[]>();
  readonly minor = input.required<boolean>();
  protected readonly mode = signal<'existing' | 'new'>('existing');
  protected readonly editing = signal<GuardianDraft | null>(null);
  protected readonly shown = signal(false);
  protected readonly search = signal('');
  protected readonly addError = signal('');
  protected readonly available = computed(() =>
    this.choices().filter(
      (guardian) => !this.links().some((link) => link.existing && link.key === guardian.id),
    ),
  );
  protected readonly matching = computed(() => {
    const query = this.search().trim().toLowerCase();
    return this.available().filter((guardian) =>
      [guardian.firstNames, guardian.lastNames, guardian.documentNumber]
        .join(' ')
        .toLowerCase()
        .includes(query),
    );
  });
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private focusReturn?: HTMLElement;

  protected open(trigger: HTMLElement, link?: GuardianDraft): void {
    this.focusReturn = trigger;
    this.addError.set('');
    this.search.set('');
    this.editing.set(link ?? null);
    this.mode.set(link?.existing || (!link && this.available().length) ? 'existing' : 'new');
    this.shown.set(true);
    afterNextRender(
      () => {
        const dialog = this.dialog().nativeElement;
        dialog.showModal();
        dialog.querySelector<HTMLElement>('h2')?.focus();
      },
      { injector: this.injector },
    );
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected restoreFocus(): void {
    this.shown.set(false);
    if (this.focusReturn?.isConnected) this.focusReturn.focus();
  }

  protected remove(key: string): void {
    this.links.update((links) => links.filter((link) => link.key !== key));
  }

  protected save(event: SubmitEvent, form: HTMLFormElement): void {
    event.preventDefault();
    const values = new FormData(form);
    const draft = this.buildDraft(values);
    if (!draft) {
      this.addError.set('Choose a guardian or enter the required guardian details.');
      return;
    }
    this.links.update((links) => this.updateLinks(links, draft));
    this.close();
  }

  private buildDraft(values: FormData): GuardianDraft | undefined {
    const editing = this.editing();
    const existing = this.mode() === 'existing';
    const selected = this.available().find(
      (guardian) => guardian.id === field(values, 'guardianId'),
    );
    const person = existing ? (editing?.person ?? selected) : guardianFields(values);
    const relationship = field(values, 'relationship');
    if (
      !person ||
      !relationship ||
      !person.firstNames ||
      !person.lastNames ||
      !person.documentType ||
      !person.documentNumber ||
      !person.phone
    )
      return undefined;
    return {
      key: editing?.key ?? selected?.id ?? crypto.randomUUID(),
      person,
      existing,
      relationship,
      isPrimaryContact: values.has('primary'),
      isResponsibleForPayment: values.has('payment'),
    };
  }

  private updateLinks(links: GuardianDraft[], draft: GuardianDraft): GuardianDraft[] {
    const updated = this.editing()
      ? links.map((link) => (link.key === draft.key ? draft : link))
      : [...links, draft];
    return draft.isPrimaryContact
      ? updated.map((link) =>
          link.key === draft.key ? link : { ...link, isPrimaryContact: false },
        )
      : updated;
  }
}
