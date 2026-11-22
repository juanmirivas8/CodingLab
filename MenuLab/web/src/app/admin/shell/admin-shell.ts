import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { StaffSession } from '../../shared/staff-session';

/** Back-office frame: organization switcher, verify-email notice, navigation and sign-out. */
@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink],
  template: `
    <header>
      <main>
        <div class="row">
          <strong>MenuLab back office</strong>
          @if (session.me(); as me) {
            @if (me.organizations.length > 1) {
              <label class="row">Organization
                <select [value]="session.currentOrgId()" (change)="switchTo($any($event.target).value)">
                  @for (org of me.organizations; track org.id) {
                    <option [value]="org.id">{{ org.name }}</option>
                  }
                </select>
              </label>
            } @else if (session.currentOrg(); as org) {
              <span>{{ org.name }}</span>
            }
            <span class="muted">{{ me.email }}</span>
            <button type="button" class="secondary" (click)="signOut()">Sign out</button>
          }
        </div>
        <nav aria-label="Back office">
          <ul>
            @if (session.currentOrgId(); as orgId) {
              <li><a [routerLink]="['/admin/orgs', orgId]">Brands &amp; locations</a></li>
              <li><a [routerLink]="['/admin/orgs', orgId, 'capabilities', 'organization', orgId]">Guest capabilities</a></li>
              <li><a [routerLink]="['/admin/orgs', orgId, 'staff']">Staff</a></li>
            }
            <li><a routerLink="/admin/account">My account</a></li>
            @if (session.me()?.isPlatformAdmin) {
              <li><a routerLink="/admin/platform">Platform</a></li>
            }
          </ul>
        </nav>
        @if (session.me(); as me) {
          @if (!me.emailConfirmed) {
            <p class="notice" role="status">
              Verify your email: your locations become reachable by guests once you follow the link we sent to {{ me.email }}.
              <button type="button" class="secondary" (click)="resend()">Send it again</button>
              @if (resent()) { <span class="ok">Sent.</span> }
            </p>
          }
        }
      </main>
    </header>
    <router-outlet />
  `,
})
export class AdminShell {
  protected readonly session = inject(StaffSession);
  private readonly router = inject(Router);
  private readonly http = inject(HttpClient);
  protected readonly resent = signal(false);

  async switchTo(orgId: string): Promise<void> {
    this.session.currentOrgId.set(orgId);
    await this.router.navigate(['/admin/orgs', orgId]);
  }

  async resend(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/staff/email/resend', {}));
    this.resent.set(true);
  }

  async signOut(): Promise<void> {
    await this.session.signOut();
    await this.router.navigateByUrl('/admin/signin');
  }
}
