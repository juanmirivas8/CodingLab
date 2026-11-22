import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Providers } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { StaffSession } from '../../shared/staff-session';
import { getPasskey, passkeysSupported } from '../../shared/webauthn';

const ERROR_MESSAGES: Record<string, string> = {
  no_staff_account: 'No staff account exists for that login.',
  organization_suspended: 'Your organization is suspended. Contact MenuLab support.',
  external_failed: 'Signing in with that provider did not work. Please try again.',
  invitation_invalid: 'That invitation is no longer valid.',
};

/** Staff sign-in: email + password (then 2FA when enabled), configured external providers, or a passkey. */
@Component({
  selector: 'app-signin-page',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <main>
      <h1>Staff sign-in</h1>
      @if (message(); as text) {
        <p class="error" role="alert">{{ text }}</p>
      }

      @if (step() === 'password') {
        <form [formGroup]="passwordForm" (ngSubmit)="signIn()">
          <label>Email <input type="email" formControlName="email" autocomplete="username webauthn" required /></label>
          <label>Password <input type="password" formControlName="password" autocomplete="current-password" required /></label>
          <button type="submit" [disabled]="busy()">Sign in</button>
        </form>
        <p><a routerLink="/admin/forgot-password">Forgot your password?</a></p>

        <div class="row" aria-label="Other ways to sign in">
          @for (provider of providers(); track provider) {
            <a class="button" [href]="'/api/auth/staff/external/' + provider">Sign in with {{ provider }}</a>
          }
          @if (canUsePasskeys) {
            <button type="button" class="secondary" (click)="signInWithPasskey()" [disabled]="busy()">Sign in with a passkey</button>
          }
        </div>
      } @else {
        <form [formGroup]="codeForm" (ngSubmit)="verifyCode()">
          <p>Enter the code from your authenticator app{{ codeForm.controls.isRecoveryCode.value ? ' or a recovery code' : '' }}.</p>
          <label>Code <input formControlName="code" autocomplete="one-time-code" inputmode="numeric" required /></label>
          <label class="row"><input type="checkbox" formControlName="isRecoveryCode" /> Use a recovery code</label>
          <button type="submit" [disabled]="busy()">Verify</button>
        </form>
      }
    </main>
  `,
})
export class SigninPage implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly session = inject(StaffSession);
  private readonly fb = inject(NonNullableFormBuilder);

  /** Error code passed back by the external sign-in callback. */
  readonly error = input<string>();

  protected readonly step = signal<'password' | 'twoFactor'>('password');
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly providers = signal<string[]>([]);
  protected readonly canUsePasskeys = passkeysSupported();

  protected readonly passwordForm = this.fb.group({ email: '', password: '' });
  protected readonly codeForm = this.fb.group({ code: '', isRecoveryCode: false });

  ngOnInit(): void {
    const code = this.error();
    if (code) this.message.set(ERROR_MESSAGES[code] ?? 'Sign-in failed.');
    this.http.get<Providers>('/api/auth/providers').subscribe({ next: (p) => this.providers.set(p.staff), error: () => undefined });
  }

  async signIn(): Promise<void> {
    const { email, password } = this.passwordForm.getRawValue();
    await this.run(async () => {
      if ((await this.session.signIn(email, password)) === 'twoFactorRequired') {
        this.step.set('twoFactor');
      } else {
        await this.enterBackOffice();
      }
    });
  }

  async verifyCode(): Promise<void> {
    const { code, isRecoveryCode } = this.codeForm.getRawValue();
    await this.run(async () => {
      await this.session.signInTwoFactor(code, isRecoveryCode);
      await this.enterBackOffice();
    });
  }

  async signInWithPasskey(): Promise<void> {
    await this.run(async () => {
      const options = await firstValueFrom(this.http.post('/api/auth/staff/passkey/request-options', {}, { responseType: 'text' }));
      await firstValueFrom(this.http.post('/api/auth/staff/passkey/signin', { credentialJson: await getPasskey(options) }));
      await this.session.refreshAntiforgery();
      await this.enterBackOffice();
    });
  }

  private async enterBackOffice(): Promise<void> {
    await this.session.load();
    await this.router.navigateByUrl('/admin');
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.message.set(null);
    try {
      await action();
    } catch (error) {
      const problem: Problem = toProblem(error);
      this.message.set(problem.title);
    } finally {
      this.busy.set(false);
    }
  }
}
