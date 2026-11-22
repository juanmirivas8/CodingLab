import { HttpClient } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { Problem, toProblem } from '../shared/problem';

@Component({
  selector: 'app-guest-reset-password-page',
  imports: [ReactiveFormsModule],
  template: `
    <main>
      <h1>Choose a new password</h1>
      @if (done()) {
        <p class="ok" role="status">Your password was changed.</p>
      } @else {
        @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
        <form [formGroup]="form" (ngSubmit)="reset()">
          <label>New password (at least 12 characters) <input type="password" formControlName="newPassword" autocomplete="new-password" /></label>
          <button type="submit">Change password</button>
        </form>
      }
    </main>
  `,
})
export class GuestResetPasswordPage {
  private readonly http = inject(HttpClient);
  readonly uid = input<string>();
  readonly token = input<string>();
  protected readonly done = signal(false);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({ newPassword: '' });

  async reset(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/guest/password/reset', { userId: this.uid(), token: this.token(), ...this.form.getRawValue() }));
      this.done.set(true);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
