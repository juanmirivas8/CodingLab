import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Providers } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { StaffSession } from '../../shared/staff-session';
import { createPasskey, passkeysSupported } from '../../shared/webauthn';

interface Invitation { organizationName: string; email: string; role: string; accountExists: boolean; isAccepted: boolean }

/** Target of an invitation link: create a password, a passkey or link Google/Microsoft — or accept with an existing account. */
@Component({
  selector: 'app-accept-invitation-page',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <main>
      <h1>Staff invitation</h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
      @if (invitation(); as inv) {
        <p>You are invited to <strong>{{ inv.organizationName }}</strong> as {{ inv.role }} ({{ inv.email }}).</p>
        @if (inv.accountExists) {
          <p>You already have a staff account. <a routerLink="/admin/signin">Sign in</a> as {{ inv.email }}, then come back to this link.</p>
          <button type="button" (click)="accept(null)">Accept with my signed-in account</button>
        } @else {
          <form [formGroup]="form" (ngSubmit)="accept(form.getRawValue().password)">
            <label>Create a password (at least 12 characters)
              <input type="password" formControlName="password" autocomplete="new-password" />
            </label>
            <button type="submit">Accept and create my account</button>
          </form>
          @if (canUsePasskeys) {
            <button type="button" class="secondary" (click)="acceptWithPasskey()">Accept with a passkey instead</button>
          }
          @for (provider of providers(); track provider) {
            <a [href]="'/api/auth/staff/external/' + provider + '?invitation=' + token()">Accept with {{ provider }}</a>
          }
        }
      }
    </main>
  `,
})
export class AcceptInvitationPage implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = inject(StaffSession);
  readonly token = input<string>();
  protected readonly invitation = signal<Invitation | null>(null);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly providers = signal<string[]>([]);
  protected readonly canUsePasskeys = passkeysSupported();
  protected readonly form = inject(NonNullableFormBuilder).group({ password: '' });

  async ngOnInit(): Promise<void> {
    this.http.get<Providers>('/api/auth/providers').subscribe({ next: (p) => this.providers.set(p.staff), error: () => undefined });
    try {
      this.invitation.set(await firstValueFrom(this.http.get<Invitation>(`/api/invitations/${this.token()}`)));
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  async accept(password: string | null): Promise<void> {
    try {
      await firstValueFrom(this.http.post(`/api/invitations/${this.token()}/accept`, { password }));
      await this.session.refreshAntiforgery();
      await this.session.load();
      await this.router.navigateByUrl('/admin');
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  /** Creates the account without a password, then registers a passkey on it straight away. */
  async acceptWithPasskey(): Promise<void> {
    try {
      await firstValueFrom(this.http.post(`/api/invitations/${this.token()}/accept`, { password: null }));
      await this.session.refreshAntiforgery();
      const options = await firstValueFrom(this.http.post('/api/auth/staff/passkeys/creation-options', {}, { responseType: 'text' }));
      await firstValueFrom(this.http.post('/api/auth/staff/passkeys', { credentialJson: await createPasskey(options), name: 'Passkey' }));
      await this.session.load();
      await this.router.navigateByUrl('/admin');
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
