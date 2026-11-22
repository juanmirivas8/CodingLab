import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { Problem, toProblem } from '../../shared/problem';
import { StaffSession } from '../../shared/staff-session';
import { createPasskey, passkeysSupported } from '../../shared/webauthn';
import { BackOfficeApi, Passkey } from '../back-office-api';

interface TwoFactorSetup { enabled: boolean; sharedKey: string; authenticatorUri: string; recoveryCodesLeft: number }

/** The signed-in staff member's passkeys and authenticator-app two-factor authentication. */
@Component({
  selector: 'app-account-page',
  imports: [ReactiveFormsModule],
  template: `
    <main>
      <h1>My account</h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }

      <section>
        <h2>Passkeys</h2>
        <ul>
          @for (passkey of passkeys(); track passkey.id) {
            <li class="row">{{ passkey.name }} <span class="muted">added {{ passkey.createdAt.slice(0, 10) }}</span>
              <button type="button" class="secondary" (click)="removePasskey(passkey)" [attr.aria-label]="'Remove passkey ' + passkey.name">Remove</button></li>
          } @empty { <li class="muted">No passkeys yet.</li> }
        </ul>
        @if (canUsePasskeys) {
          <form class="row" [formGroup]="passkeyForm" (ngSubmit)="addPasskey()">
            <label>Name <input formControlName="name" /></label>
            <button type="submit">Add a passkey</button>
          </form>
        } @else {
          <p class="muted">This browser does not support passkeys.</p>
        }
      </section>

      <section>
        <h2>Two-factor authentication</h2>
        @if (twoFactor(); as tf) {
          @if (tf.enabled) {
            <p class="ok">Enabled. {{ tf.recoveryCodesLeft }} recovery codes left.</p>
            <button type="button" class="danger" (click)="disableTwoFactor()">Turn off</button>
          } @else {
            <p>Add MenuLab to your authenticator app with this key, then enter the code it shows.</p>
            <p><code>{{ tf.sharedKey }}</code></p>
            <form class="row" [formGroup]="codeForm" (ngSubmit)="enableTwoFactor()">
              <label>Code <input formControlName="code" inputmode="numeric" autocomplete="one-time-code" /></label>
              <button type="submit">Turn on</button>
            </form>
          }
        }
        @if (recoveryCodes().length) {
          <div class="notice" role="status">
            <p>Save these recovery codes somewhere safe. Each works once.</p>
            <ul>@for (code of recoveryCodes(); track code) { <li><code>{{ code }}</code></li> }</ul>
          </div>
        }
      </section>
    </main>
  `,
})
export class AccountPage implements OnInit {
  private readonly api = inject(BackOfficeApi);
  private readonly http = inject(HttpClient);
  private readonly session = inject(StaffSession);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly canUsePasskeys = passkeysSupported();
  protected readonly passkeys = signal<Passkey[]>([]);
  protected readonly twoFactor = signal<TwoFactorSetup | null>(null);
  protected readonly recoveryCodes = signal<string[]>([]);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly passkeyForm = this.fb.group({ name: 'My device' });
  protected readonly codeForm = this.fb.group({ code: '' });

  ngOnInit(): void {
    void this.load();
  }

  async addPasskey(): Promise<void> {
    await this.run(async () => {
      const credential = await createPasskey(await this.api.passkeyCreationOptions());
      await this.api.addPasskey(credential, this.passkeyForm.getRawValue().name);
    });
  }

  async removePasskey(passkey: Passkey): Promise<void> {
    await this.run(() => this.api.removePasskey(passkey.id));
  }

  async enableTwoFactor(): Promise<void> {
    await this.run(async () => {
      const result = await firstValueFrom(this.http.post<{ recoveryCodes: string[] }>('/api/auth/staff/2fa/enable', this.codeForm.getRawValue()));
      this.recoveryCodes.set(result.recoveryCodes);
      await this.session.load();
    });
  }

  async disableTwoFactor(): Promise<void> {
    await this.run(() => firstValueFrom(this.http.post('/api/auth/staff/2fa/disable', {})));
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    this.problem.set(null);
    try {
      await action();
      await this.load();
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async load(): Promise<void> {
    const [passkeys, twoFactor] = await Promise.all([this.api.passkeys(), firstValueFrom(this.http.get<TwoFactorSetup>('/api/auth/staff/2fa'))]);
    this.passkeys.set(passkeys);
    this.twoFactor.set(twoFactor);
  }
}
