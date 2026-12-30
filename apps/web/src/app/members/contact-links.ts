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
import { ContactFields } from './contact-fields';
import {
  Contact,
  ContactInput,
  ContactLink,
  ContactLinkInput,
  Responsibilities,
  contactFields,
  field,
} from './members-api';

export interface ContactDraft extends Responsibilities {
  key: string;
  person: ContactInput;
  existing: boolean;
}

export function existingContactDraft(link: ContactLink): ContactDraft {
  return { ...link, key: link.contact.id, person: link.contact, existing: true };
}

export function contactLinkInput(link: ContactDraft): ContactLinkInput {
  const attributes = {
    relationship: link.relationship?.trim() || null,
    isGuardian: link.isGuardian,
    isPrimaryContact: link.isPrimaryContact,
    isResponsibleForPayment: link.isResponsibleForPayment,
    isEmergencyContact: link.isEmergencyContact,
  };
  return link.existing
    ? { ...attributes, contactId: link.key }
    : { ...attributes, contact: link.person };
}

function comparable(value: string): string {
  return value.normalize('NFD').replaceAll(/\p{M}/gu, '').toLowerCase().trim();
}

@Component({
  selector: 'app-contact-links',
  imports: [ContactFields],
  templateUrl: './contact-links.html',
  styleUrl: './members.css',
})
export class ContactLinks {
  readonly links = model.required<ContactDraft[]>();
  readonly choices = input.required<Contact[]>();
  readonly minor = input.required<boolean>();
  protected readonly mode = signal<'existing' | 'new'>('existing');
  protected readonly editing = signal<ContactDraft | null>(null);
  protected readonly shown = signal(false);
  protected readonly search = signal('');
  protected readonly addError = signal('');
  protected readonly guardianRole = signal(false);
  protected readonly available = computed(() =>
    this.choices().filter(
      (person) => !this.links().some((link) => link.existing && link.key === person.id),
    ),
  );
  protected readonly matching = computed(() => {
    const query = comparable(this.search());
    return this.available().filter((person) =>
      comparable([person.firstNames, person.lastNames, person.documentNumber].join(' ')).includes(
        query,
      ),
    );
  });
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private focusReturn?: HTMLElement;

  protected open(trigger: HTMLElement, link?: ContactDraft): void {
    this.focusReturn = trigger;
    this.addError.set('');
    this.search.set('');
    this.editing.set(link ?? null);
    this.guardianRole.set(link?.isGuardian ?? false);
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
    this.addError.set('');
    const values = new FormData(form);
    const editing = this.editing();
    const existing = this.mode() === 'existing';
    const selected = this.available().find((person) => person.id === field(values, 'contactId'));
    const person = existing ? (editing?.person ?? selected) : contactFields(values);
    const responsibilities = {
      relationship: field(values, 'relationship') || null,
      isGuardian: values.has('guardian'),
      isPrimaryContact: values.has('primary'),
      isResponsibleForPayment: values.has('payment'),
      isEmergencyContact: values.has('emergency'),
    };
    const problem = this.validateLink(person, responsibilities, editing);
    if (!person || problem) {
      this.addError.set(problem);
      return;
    }

    const draft = {
      ...responsibilities,
      key: editing?.key ?? selected?.id ?? crypto.randomUUID(),
      person,
      existing,
    };
    this.links.update((links) => this.updateLinks(links, draft));
    this.close();
  }

  private validateLink(
    person: ContactInput | undefined,
    roles: Responsibilities,
    editing: ContactDraft | null,
  ): string {
    if (!person?.firstNames || !person.phone)
      return 'Selecciona un contacto o ingresa su nombre y teléfono.';
    if (!(
      roles.isGuardian ||
      roles.isPrimaryContact ||
      roles.isResponsibleForPayment ||
      roles.isEmergencyContact
    )) {
      return 'Selecciona al menos una responsabilidad.';
    }
    if (roles.isGuardian && !roles.relationship)
      return 'Indica el parentesco o la relación del acudiente con el deportista.';
    if (
      roles.isGuardian &&
      !editing?.isGuardian &&
      !(person.lastNames && person.documentType && person.documentNumber)
    ) {
      return 'El acudiente debe tener apellido y documento de identificación. Actualiza primero sus datos.';
    }
    if (this.mode() === 'new' && Boolean(person.documentType) !== Boolean(person.documentNumber)) {
      return 'Ingresa el tipo y el número de documento o deja ambos campos en blanco.';
    }
    return '';
  }

  private updateLinks(links: ContactDraft[], draft: ContactDraft): ContactDraft[] {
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
