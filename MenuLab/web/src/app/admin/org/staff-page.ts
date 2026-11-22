import { Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Location } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { BackOfficeApi, Invitation, StaffAssignment } from '../back-office-api';
import { FieldError } from '../../shared/field-error';

const ROLES = ['OrgOwner', 'OrgAdmin', 'BrandManager', 'LocationManager', 'Staff'] as const;

/** Staff role assignments and invitations of one Organization (within the staff member's scope). */
@Component({
  selector: 'app-staff-page',
  imports: [ReactiveFormsModule, FieldError],
  template: `
    <main>
      <h1>Staff</h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
      @if (sent()) { <p class="ok" role="status">Invitation sent.</p> }

      <table>
        <thead><tr><th scope="col">Email</th><th scope="col">Role</th><th scope="col">Scope</th><th scope="col"><span class="sr-only">Actions</span></th></tr></thead>
        <tbody>
          @for (a of staff(); track a.id) {
            <tr>
              <td>{{ a.email }}</td><td>{{ a.role }}</td><td>{{ scopeName(a.scopeType, a.scopeId) }}</td>
              <td>@if (a.canRemove) { <button type="button" class="secondary" (click)="remove(a)">Remove role</button> }</td>
            </tr>
          }
        </tbody>
      </table>

      <h2>Invite someone</h2>
      <form [formGroup]="form" (ngSubmit)="invite()">
        <label>Email <input type="email" formControlName="email" aria-describedby="err-email" />
          <app-field-error [problem]="problem()" field="email" id="err-email" /></label>
        <label>Role
          <select formControlName="role">
            @for (role of roles; track role) { <option [value]="role">{{ role }}</option> }
          </select>
        </label>
        @if (form.controls.role.value === 'BrandManager') {
          <label>Brand
            <select formControlName="scopeId">
              @for (b of brands(); track b.id) { <option [value]="b.id">{{ b.name }}</option> }
            </select>
          </label>
        } @else if (form.controls.role.value === 'LocationManager' || form.controls.role.value === 'Staff') {
          <label>Location
            <select formControlName="scopeId">
              @for (l of locations(); track l.id) { <option [value]="l.id">{{ l.name }}</option> }
            </select>
          </label>
        }
        <button type="submit">Send invitation</button>
      </form>

      <h2>Pending invitations</h2>
      <ul>
        @for (i of invitations(); track i.id) {
          <li>{{ i.email }} — {{ i.role }} @if (i.isExpired) { <span class="muted">(expired, send a new one)</span> }</li>
        } @empty { <li class="muted">None.</li> }
      </ul>
    </main>
  `,
})
export class StaffPage {
  private readonly api = inject(BackOfficeApi);
  readonly orgId = input.required<string>();
  protected readonly roles = ROLES;
  protected readonly staff = signal<StaffAssignment[]>([]);
  protected readonly invitations = signal<Invitation[]>([]);
  protected readonly brands = signal<{ id: string; name: string }[]>([]);
  protected readonly locations = signal<Location[]>([]);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly sent = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({ email: '', role: 'Staff', scopeId: '' });

  constructor() {
    effect(() => void this.load(this.orgId()));
  }

  protected scopeName(type: string, id: string): string {
    if (type === 'Organization') return 'Whole organization';
    return (type === 'Brand' ? this.brands() : this.locations()).find((s) => s.id === id)?.name ?? type;
  }

  async invite(): Promise<void> {
    const v = this.form.getRawValue();
    this.problem.set(null);
    this.sent.set(false);
    try {
      await this.api.invite(this.orgId(), v.email, v.role, v.scopeId || null);
      this.sent.set(true);
      this.form.controls.email.reset();
      await this.load(this.orgId());
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  async remove(assignment: StaffAssignment): Promise<void> {
    this.problem.set(null);
    try {
      await this.api.removeAssignment(this.orgId(), assignment.id);
      await this.load(this.orgId());
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async load(orgId: string): Promise<void> {
    try {
      const [staff, invitations, brands, locations] = await Promise.all([
        this.api.staff(orgId), this.api.invitations(orgId), this.api.brands(orgId), this.api.locations(orgId),
      ]);
      this.staff.set(staff);
      this.invitations.set(invitations);
      this.brands.set(brands);
      this.locations.set(locations);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
