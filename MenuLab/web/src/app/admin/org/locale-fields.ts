import { Component, input } from '@angular/core';
import { FormGroup, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { FieldError } from '../../shared/field-error';
import { LocaleSettings } from '../../shared/models';
import { Problem } from '../../shared/problem';

export function localeGroup(fb: NonNullableFormBuilder, value?: LocaleSettings) {
  return fb.group({
    defaultLanguage: value?.defaultLanguage ?? 'es',
    supportedLanguages: value?.supportedLanguages.join(', ') ?? 'es',
    currency: value?.currency ?? 'EUR',
    timeZone: value?.timeZone ?? 'Europe/Madrid',
    taxDisplayMode: value?.taxDisplayMode ?? 'TaxInclusive',
  });
}

export function toLocale(raw: ReturnType<ReturnType<typeof localeGroup>['getRawValue']>): LocaleSettings {
  return { ...raw, supportedLanguages: raw.supportedLanguages.split(',').map((s) => s.trim()).filter(Boolean), taxDisplayMode: raw.taxDisplayMode as LocaleSettings['taxDisplayMode'] };
}

/** Language, currency, time zone and tax display inputs, with API errors under "{prefix}.{field}". */
@Component({
  selector: 'app-locale-fields',
  imports: [ReactiveFormsModule, FieldError],
  template: `
    <fieldset [formGroup]="group()">
      <legend>Locale</legend>
      <label>Default language <input formControlName="defaultLanguage" [attr.aria-describedby]="prefix() + '-lang'" />
        <app-field-error [problem]="problem()" [field]="prefix() + '.defaultLanguage'" [id]="prefix() + '-lang'" /></label>
      <label>Supported languages <input formControlName="supportedLanguages" [attr.aria-describedby]="prefix() + '-langs'" />
        <app-field-error [problem]="problem()" [field]="prefix() + '.supportedLanguages'" [id]="prefix() + '-langs'" /></label>
      <label>Currency <input formControlName="currency" [attr.aria-describedby]="prefix() + '-cur'" />
        <app-field-error [problem]="problem()" [field]="prefix() + '.currency'" [id]="prefix() + '-cur'" /></label>
      <label>Time zone <input formControlName="timeZone" [attr.aria-describedby]="prefix() + '-tz'" />
        <app-field-error [problem]="problem()" [field]="prefix() + '.timeZone'" [id]="prefix() + '-tz'" /></label>
      <label>Prices are shown
        <select formControlName="taxDisplayMode">
          <option value="TaxInclusive">including tax</option>
          <option value="TaxExclusive">without tax</option>
        </select>
      </label>
    </fieldset>
  `,
})
export class LocaleFields {
  readonly group = input.required<FormGroup>();
  readonly prefix = input.required<string>();
  readonly problem = input<Problem | null>(null);
}
