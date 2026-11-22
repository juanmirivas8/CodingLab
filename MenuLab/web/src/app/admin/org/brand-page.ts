import { Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Brand } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { BackOfficeApi } from '../back-office-api';
import { FieldError } from '../../shared/field-error';
import { LocaleFields, localeGroup, toLocale } from './locale-fields';

/** Edit a Brand and its locale defaults (copied to new Locations); deactivate or reactivate it. */
@Component({
  selector: 'app-brand-page',
  imports: [ReactiveFormsModule, RouterLink, FieldError, LocaleFields],
  template: `
    <main>
      @if (brand(); as b) {
        <h1>{{ b.name }} @if (!b.isActive) { <span class="muted">(inactive)</span> }</h1>
        <p><a [routerLink]="['/admin/orgs', orgId(), 'capabilities', 'brand', b.id]">Guest capabilities of this brand</a></p>
        @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
        @if (saved()) { <p class="ok" role="status">Saved.</p> }
        <form [formGroup]="form" (ngSubmit)="save()">
          <label>Name <input formControlName="name" aria-describedby="err-name" />
            <app-field-error [problem]="problem()" field="name" id="err-name" /></label>
          <app-locale-fields [group]="form.controls.localeDefaults" prefix="localeDefaults" [problem]="problem()" />
          <button type="submit">Save</button>
        </form>
        <p>
          <button type="button" [class.danger]="b.isActive" (click)="toggleActive(b)">{{ b.isActive ? 'Deactivate brand' : 'Reactivate brand' }}</button>
          <span class="muted"> Deactivating makes all its locations unavailable to guests.</span>
        </p>
      }
    </main>
  `,
})
export class BrandPage {
  private readonly api = inject(BackOfficeApi);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly orgId = input.required<string>();
  readonly brandId = input.required<string>();
  protected readonly brand = signal<Brand | null>(null);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly saved = signal(false);
  protected readonly form = this.fb.group({ name: '', localeDefaults: localeGroup(this.fb) });

  constructor() {
    effect(() => void this.load(this.orgId(), this.brandId()));
  }

  async save(): Promise<void> {
    const v = this.form.getRawValue();
    await this.run(() => this.api.updateBrand(this.orgId(), this.brandId(), v.name, toLocale(v.localeDefaults)));
  }

  async toggleActive(brand: Brand): Promise<void> {
    await this.run(() => this.api.setBrandActive(this.orgId(), brand.id, !brand.isActive));
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    this.problem.set(null);
    this.saved.set(false);
    try {
      await action();
      this.saved.set(true);
      await this.load(this.orgId(), this.brandId());
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async load(orgId: string, brandId: string): Promise<void> {
    try {
      const brand = await this.api.brand(orgId, brandId);
      this.brand.set(brand);
      this.form.setControl('localeDefaults', localeGroup(this.fb, brand.localeDefaults));
      this.form.controls.name.setValue(brand.name);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
