import { HttpClient } from '@angular/common/http';
import { Component, PLATFORM_ID, inject, input, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { FieldError } from '../shared/field-error';
import { LOCATION_TYPES, Providers } from '../shared/models';
import { Problem, toProblem } from '../shared/problem';

interface PendingExternal { provider: string; email: string | null; emailVerified: boolean }

/** Self-service sign-up: Organization, first Brand and Location, locale settings and the owner's account. */
@Component({
  selector: 'app-signup-page',
  imports: [ReactiveFormsModule, FieldError],
  template: `
    <main>
      <h1>Sign up your business</h1>
      @if (problem(); as p) {
        <p class="error" role="alert">{{ p.title }}</p>
      }
      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <label>Organization name
          <input formControlName="organizationName" autocomplete="organization" aria-describedby="err-org" required />
          <app-field-error [problem]="problem()" field="organizationName" id="err-org" />
        </label>

        <label class="row"><input type="checkbox" formControlName="singleVenue" /> I run a single venue</label>

        @if (!form.controls.singleVenue.value) {
          <label>First brand name
            <input formControlName="brandName" aria-describedby="err-brand" />
            <app-field-error [problem]="problem()" field="brandName" id="err-brand" />
          </label>
          <label>First location name
            <input formControlName="locationName" aria-describedby="err-location" />
            <app-field-error [problem]="problem()" field="locationName" id="err-location" />
          </label>
        }

        <label>Location type
          <select formControlName="locationType">
            @for (type of locationTypes; track type) {
              <option [value]="type">{{ type }}</option>
            }
          </select>
        </label>

        <fieldset>
          <legend>Country and locale</legend>
          <label>Default language (e.g. es, en-GB)
            <input formControlName="defaultLanguage" aria-describedby="err-lang" />
            <app-field-error [problem]="problem()" field="locale.defaultLanguage" id="err-lang" />
          </label>
          <label>Supported languages (comma-separated)
            <input formControlName="supportedLanguages" aria-describedby="err-langs" />
            <app-field-error [problem]="problem()" field="locale.supportedLanguages" id="err-langs" />
          </label>
          <label>Currency (ISO 4217, e.g. EUR)
            <input formControlName="currency" aria-describedby="err-currency" />
            <app-field-error [problem]="problem()" field="locale.currency" id="err-currency" />
          </label>
          <label>Time zone (e.g. Europe/Madrid)
            <input formControlName="timeZone" aria-describedby="err-tz" />
            <app-field-error [problem]="problem()" field="locale.timeZone" id="err-tz" />
          </label>
          <label>Prices are shown
            <select formControlName="taxDisplayMode">
              <option value="TaxInclusive">including tax</option>
              <option value="TaxExclusive">without tax (added later)</option>
            </select>
          </label>
        </fieldset>

        <fieldset>
          <legend>Your staff account</legend>
          @if (pendingExternal(); as ext) {
            <p class="notice">Signing up with {{ ext.provider }} as {{ ext.email }}.</p>
          } @else {
            <label>Email
              <input type="email" formControlName="ownerEmail" autocomplete="email" aria-describedby="err-email" />
              <app-field-error [problem]="problem()" field="owner.email" id="err-email" />
            </label>
            <label>Password (at least 12 characters)
              <input type="password" formControlName="ownerPassword" autocomplete="new-password" aria-describedby="err-password" />
              <app-field-error [problem]="problem()" field="owner.password" id="err-password" />
            </label>
            @for (provider of signupProviders(); track provider) {
              <a [href]="'/api/auth/staff/external/' + provider + '?intent=signup'">Sign up with {{ provider }}</a>
            }
          }
        </fieldset>

        <button type="submit" [disabled]="busy()">Create my organization</button>
      </form>
    </main>
  `,
})
export class SignupPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  /** Set (as "1") when returning from a Google/Microsoft sign-up round trip. */
  readonly external = input<string>();

  protected readonly locationTypes = LOCATION_TYPES;
  protected readonly problem = signal<Problem | null>(null);
  protected readonly busy = signal(false);
  protected readonly pendingExternal = signal<PendingExternal | null>(null);
  protected readonly signupProviders = signal<string[]>([]);

  protected readonly form = inject(NonNullableFormBuilder).group({
    organizationName: '',
    singleVenue: true,
    brandName: '',
    locationName: '',
    locationType: 'Restaurant',
    defaultLanguage: 'es',
    supportedLanguages: 'es, en',
    currency: 'EUR',
    timeZone: 'Europe/Madrid',
    taxDisplayMode: 'TaxInclusive',
    ownerEmail: '',
    ownerPassword: '',
  });

  constructor() {
    if (isPlatformBrowser(inject(PLATFORM_ID))) {
      this.http.get<Providers>('/api/auth/providers').subscribe({ next: (p) => this.signupProviders.set(p.staff), error: () => undefined });
      queueMicrotask(() => {
        if (this.external()) {
          this.http.get<PendingExternal>('/api/signup/external').subscribe({ next: (p) => this.pendingExternal.set(p), error: () => undefined });
        }
      });
    }
  }

  async submit(): Promise<void> {
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.problem.set(null);
    try {
      await firstValueFrom(this.http.post('/api/signup', {
        organizationName: v.organizationName,
        singleVenue: v.singleVenue,
        brandName: v.brandName,
        locationName: v.locationName,
        locationType: v.locationType,
        locale: {
          defaultLanguage: v.defaultLanguage,
          supportedLanguages: v.supportedLanguages.split(',').map((s) => s.trim()).filter(Boolean),
          currency: v.currency,
          timeZone: v.timeZone,
          taxDisplayMode: v.taxDisplayMode,
        },
        ownerEmail: v.ownerEmail,
        ownerPassword: v.ownerPassword,
        useExternalLogin: this.pendingExternal() !== null,
      }));
      await firstValueFrom(this.http.get('/api/antiforgery'));
      await this.router.navigateByUrl('/admin');
    } catch (error) {
      this.problem.set(toProblem(error));
    } finally {
      this.busy.set(false);
    }
  }
}
