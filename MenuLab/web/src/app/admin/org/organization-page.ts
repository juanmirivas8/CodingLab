import { Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Brand, LOCATION_TYPES, Location, LocationType } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { StaffSession } from '../../shared/staff-session';
import { BackOfficeApi } from '../back-office-api';
import { FieldError } from '../../shared/field-error';
import { LocaleFields, localeGroup, toLocale } from './locale-fields';

/** Brands and Locations of one Organization, as far as the signed-in staff member may see them. */
@Component({
  selector: 'app-organization-page',
  imports: [ReactiveFormsModule, RouterLink, FieldError, LocaleFields],
  template: `
    <main>
      <h1>Brands &amp; locations</h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }

      @for (brand of brands(); track brand.id) {
        <section>
          <h2><a [routerLink]="['/admin/orgs', orgId(), 'brands', brand.id]">{{ brand.name }}</a> @if (!brand.isActive) { <span class="muted">(inactive)</span> }</h2>
          <ul>
            @for (location of locationsOf(brand.id); track location.id) {
              <li>
                <a [routerLink]="['/admin/orgs', orgId(), 'locations', location.id]">{{ location.name }}</a>
                <span class="muted"> — {{ location.type }}, {{ location.guestPath }}</span>
                @if (!location.isActive) { <span class="muted">(inactive)</span> }
              </li>
            }
          </ul>
          <form class="row" [formGroup]="locationForm" (ngSubmit)="addLocation(brand.id)" [attr.aria-label]="'Add a location to ' + brand.name">
            <label>New location <input formControlName="name" /></label>
            <label>Type
              <select formControlName="type">
                @for (type of locationTypes; track type) { <option [value]="type">{{ type }}</option> }
              </select>
            </label>
            <button type="submit">Add location</button>
          </form>
        </section>
      } @empty {
        <p>No brands visible to you.</p>
      }

      @if (isOrgAdmin()) {
        <section>
          <h2>Add a brand</h2>
          <form [formGroup]="brandForm" (ngSubmit)="addBrand()">
            <label>Brand name <input formControlName="name" aria-describedby="err-brand-name" />
              <app-field-error [problem]="problem()" field="name" id="err-brand-name" /></label>
            <app-locale-fields [group]="brandForm.controls.localeDefaults" prefix="localeDefaults" [problem]="problem()" />
            <button type="submit">Create brand</button>
          </form>
        </section>
      }
    </main>
  `,
})
export class OrganizationPage {
  private readonly api = inject(BackOfficeApi);
  private readonly session = inject(StaffSession);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly orgId = input.required<string>();

  protected readonly locationTypes = LOCATION_TYPES;
  protected readonly brands = signal<Brand[]>([]);
  protected readonly locations = signal<Location[]>([]);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly brandForm = this.fb.group({ name: '', localeDefaults: localeGroup(this.fb) });
  protected readonly locationForm = this.fb.group({ name: '', type: 'Restaurant' as LocationType });

  constructor() {
    effect(() => {
      const orgId = this.orgId();
      this.session.currentOrgId.set(orgId);
      void this.reload(orgId);
    });
  }

  protected isOrgAdmin(): boolean {
    return this.session.currentOrg()?.roles.some((r) => r.role === 'OrgOwner' || r.role === 'OrgAdmin') ?? false;
  }

  protected locationsOf(brandId: string): Location[] {
    return this.locations().filter((l) => l.brandId === brandId);
  }

  async addBrand(): Promise<void> {
    const v = this.brandForm.getRawValue();
    await this.run(() => this.api.createBrand(this.orgId(), v.name, toLocale(v.localeDefaults)));
    this.brandForm.controls.name.reset();
  }

  async addLocation(brandId: string): Promise<void> {
    await this.run(() => this.api.createLocation(this.orgId(), brandId, this.locationForm.getRawValue()));
    this.locationForm.controls.name.reset();
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    this.problem.set(null);
    try {
      await action();
      await this.reload(this.orgId());
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async reload(orgId: string): Promise<void> {
    try {
      const [brands, locations] = await Promise.all([this.api.brands(orgId), this.api.locations(orgId)]);
      this.brands.set(brands);
      this.locations.set(locations);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
