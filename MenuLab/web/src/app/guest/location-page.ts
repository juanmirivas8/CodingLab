import { HttpErrorResponse } from '@angular/common/http';
import { Component, PLATFORM_ID, effect, inject, input, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { toProblem } from '../shared/problem';
import { GuestApi, GuestLocation, GuestSession } from './guest-api';
import { GuestSignIn } from './guest-sign-in';

type Availability = 'loading' | 'available' | 'unavailable' | 'notYetAvailable';

/**
 * Guest entry page behind a Location's (or a table's) QR address. Rendered on the server for a fast first paint;
 * in the browser it then starts or resumes the guest session, or asks the guest to sign in when the Location requires it.
 */
@Component({
  selector: 'app-location-page',
  imports: [GuestSignIn],
  template: `
    <main>
      @switch (availability()) {
        @case ('available') {
          @if (location(); as l) {
            <h1>{{ l.locationName }}</h1>
            <p class="muted">{{ l.brandName }}</p>
            @if (l.table) { <p>Table {{ l.table.label }}</p> }

            @if (session(); as s) {
              <p class="ok" role="status">{{ s.signedIn ? 'You are signed in.' : 'Welcome! No account needed.' }}</p>
              @if (s.signedIn) {
                <button type="button" class="secondary" (click)="signOut()">Sign out</button>
              }
            } @else if (signInRequired()) {
              <p class="notice" role="status">Please sign in to continue at this location.</p>
            }

            @if (!session()?.signedIn) {
              <app-guest-sign-in [slug]="locationSlug()" [table]="tableLabel()" [methods]="l.access.signInMethods" (signedIn)="startSession()" />
            }

            @if (!l.access.viewMenu) {
              <p class="muted">The menu is not available here right now.</p>
            }
          }
        }
        @case ('notYetAvailable') {
          <h1>Not yet available</h1>
          <p>This location is not open to guests yet. Please ask the staff.</p>
        }
        @case ('unavailable') {
          <h1>Unavailable</h1>
          <p>This location is currently unavailable.</p>
        }
        @default { <p role="status">Loading…</p> }
      }
    </main>
  `,
})
export class LocationPage {
  private readonly api = inject(GuestApi);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  readonly locationSlug = input.required<string>();
  readonly tableLabel = input<string>();

  protected readonly availability = signal<Availability>('loading');
  protected readonly location = signal<GuestLocation | null>(null);
  protected readonly session = signal<GuestSession | null>(null);
  protected readonly signInRequired = signal(false);

  constructor() {
    effect(() => {
      const slug = this.locationSlug();
      const table = this.tableLabel();
      this.api.location(slug, table).subscribe({
        next: (location) => {
          this.location.set(location);
          this.availability.set('available');
          if (this.isBrowser) void this.startSession();
        },
        error: (error: unknown) => {
          const code = toProblem(error).code;
          this.availability.set(error instanceof HttpErrorResponse && code === 'not_yet_available' ? 'notYetAvailable' : 'unavailable');
        },
      });
    });
  }

  async startSession(): Promise<void> {
    try {
      const result = await this.api.startSession(this.locationSlug(), this.tableLabel());
      this.session.set(result.session);
      this.location.set(result.location);
      this.signInRequired.set(false);
    } catch (error) {
      const problem = toProblem(error);
      if (problem.code === 'sign_in_required') this.signInRequired.set(true);
      else if (problem.status === 404) this.availability.set('unavailable');
    }
  }

  async signOut(): Promise<void> {
    await this.api.signOut();
    this.session.set(null);
    await this.startSession();
  }
}
