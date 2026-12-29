import { Component, input } from '@angular/core';
import { Contact, ContactInput, documentTypes } from './members-api';

@Component({
  selector: 'app-contact-fields',
  templateUrl: './contact-fields.html',
  styleUrl: './members.css',
})
export class ContactFields {
  readonly contact = input<ContactInput>();
  readonly guardianRequired = input(false);
  readonly legacyDocumentType = input<Contact['legacyDocumentType']>();
  protected readonly documentTypes = documentTypes;
}
