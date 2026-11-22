import { Component, input } from '@angular/core';
import { Problem } from './problem';

/** Shows the API's validation messages for one field, linked to its input through aria-describedby. */
@Component({
  selector: 'app-field-error',
  template: `
    @if (messages().length) {
      <span class="field-error" [id]="id()">{{ messages().join(' ') }}</span>
    }
  `,
})
export class FieldError {
  readonly problem = input<Problem | null>(null);
  readonly field = input.required<string>();
  readonly id = input.required<string>();

  protected messages(): string[] {
    return this.problem()?.fieldErrors[this.field()] ?? [];
  }
}
