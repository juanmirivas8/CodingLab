import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-forgot-password-page',
  imports: [ReactiveFormsModule],
  template: `
    <main>
      <h1>Reset your password</h1>
      @if (sent()) {
        <p class="notice" role="status">If an account exists for that email, a reset link is on its way. It is valid for 2 hours and works once.</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="send()">
          <label>Email <input type="email" formControlName="email" autocomplete="email" required /></label>
          <button type="submit">Send reset link</button>
        </form>
      }
    </main>
  `,
})
export class ForgotPasswordPage {
  private readonly http = inject(HttpClient);
  protected readonly sent = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({ email: '' });

  async send(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/staff/password/forgot', this.form.getRawValue())).catch(() => undefined);
    this.sent.set(true); // same message whether or not the email exists
  }
}
