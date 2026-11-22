import { Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LOCATION_TYPES, Location, LocationType, Table } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { BackOfficeApi } from '../back-office-api';
import { FieldError } from '../../shared/field-error';
import { LocaleFields, localeGroup, toLocale } from './locale-fields';

/** Edit a Location (name, type, address slug, locale), manage its tables and their QR addresses. */
@Component({
  selector: 'app-location-page',
  imports: [ReactiveFormsModule, RouterLink, FieldError, LocaleFields],
  template: `
    <main>
      @if (location(); as l) {
        <h1>{{ l.name }} @if (!l.isActive) { <span class="muted">(inactive)</span> }</h1>
        <p>Guest address (Location-wide QR code): <a [href]="l.guestPath">{{ l.guestPath }}</a></p>
        <p><a [routerLink]="['/admin/orgs', orgId(), 'capabilities', 'location', l.id]">Guest capabilities of this location</a></p>
        @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
        @if (saved()) { <p class="ok" role="status">Saved.</p> }

        <form [formGroup]="form" (ngSubmit)="save()">
          <label>Name <input formControlName="name" aria-describedby="err-name" />
            <app-field-error [problem]="problem()" field="name" id="err-name" /></label>
          <label>Type
            <select formControlName="type">
              @for (type of locationTypes; track type) { <option [value]="type">{{ type }}</option> }
            </select>
          </label>
          <label>Address (slug) <input formControlName="slug" aria-describedby="err-slug" />
            <app-field-error [problem]="problem()" field="slug" id="err-slug" /></label>
          <app-locale-fields [group]="form.controls.locale" prefix="locale" [problem]="problem()" />
          <button type="submit">Save</button>
        </form>

        <section>
          <h2>Tables</h2>
          @if (tables().length === 0) {
            <p class="muted">No tables: the Location-wide QR address is the only guest entry point.</p>
          }
          <table>
            <thead><tr><th scope="col">Label</th><th scope="col">QR address</th><th scope="col"><span class="sr-only">Actions</span></th></tr></thead>
            <tbody>
              @for (table of tables(); track table.id) {
                <tr>
                  <td>{{ table.label }}</td>
                  <td><a [href]="table.guestPath">{{ table.guestPath }}</a></td>
                  <td><button type="button" class="secondary" (click)="removeTable(table)" [attr.aria-label]="'Remove table ' + table.label">Remove</button></td>
                </tr>
              }
            </tbody>
          </table>
          <form class="row" [formGroup]="tableForm" (ngSubmit)="addTable()">
            <label>New table label <input formControlName="label" aria-describedby="err-label" />
              <app-field-error [problem]="problem()" field="label" id="err-label" /></label>
            <button type="submit">Add table</button>
          </form>
        </section>

        <p><button type="button" [class.danger]="l.isActive" (click)="toggleActive(l)">{{ l.isActive ? 'Deactivate location' : 'Reactivate location' }}</button></p>
      }
    </main>
  `,
})
export class LocationPage {
  private readonly api = inject(BackOfficeApi);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly orgId = input.required<string>();
  readonly locationId = input.required<string>();

  protected readonly locationTypes = LOCATION_TYPES;
  protected readonly location = signal<Location | null>(null);
  protected readonly tables = signal<Table[]>([]);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly saved = signal(false);
  protected readonly form = this.fb.group({ name: '', type: 'Restaurant' as LocationType, slug: '', locale: localeGroup(this.fb) });
  protected readonly tableForm = this.fb.group({ label: '' });

  constructor() {
    effect(() => void this.load(this.orgId(), this.locationId()));
  }

  async save(): Promise<void> {
    const v = this.form.getRawValue();
    await this.run(() => this.api.updateLocation(this.orgId(), this.locationId(), { name: v.name, type: v.type, slug: v.slug, locale: toLocale(v.locale) }));
  }

  async addTable(): Promise<void> {
    await this.run(() => this.api.createTable(this.orgId(), this.locationId(), this.tableForm.getRawValue().label));
    this.tableForm.reset();
  }

  async removeTable(table: Table): Promise<void> {
    await this.run(() => this.api.deleteTable(this.orgId(), this.locationId(), table.id));
  }

  async toggleActive(location: Location): Promise<void> {
    await this.run(() => this.api.setLocationActive(this.orgId(), location.id, !location.isActive));
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    this.problem.set(null);
    this.saved.set(false);
    try {
      await action();
      this.saved.set(true);
      await this.load(this.orgId(), this.locationId());
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async load(orgId: string, locationId: string): Promise<void> {
    try {
      const [location, tables] = await Promise.all([this.api.location(orgId, locationId), this.api.tables(orgId, locationId)]);
      this.location.set(location);
      this.tables.set(tables);
      this.form.setControl('locale', localeGroup(this.fb, location.locale));
      this.form.patchValue({ name: location.name, type: location.type, slug: location.slug });
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
