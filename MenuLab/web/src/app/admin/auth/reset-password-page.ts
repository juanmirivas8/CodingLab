import { HttpClient } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { FieldError } from '../../shared/field-error';
import { Problem, toProblem } from '../../shared/problem';

/** Target of the emailed reset link: /admin/reset-password?uid=…&token=… */
@Component({
  selector: 'app-reset-password-page',
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  template: `
    <main>
      <h1>Choose a new password</h1>
      @if (done()) {
        <p class="ok" role="status">Your password was changed. <a routerLink="/admin/signin">Sign in</a></p>
      } @else {
        @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
        <form [formGroup]="form" (ngSubmit)="reset()">
          <label>New password (at least 12 characters)
            <input type="password" formControlName="newPassword" autocomplete="new-password" aria-describedby="err-pw" required />
            <app-field-error [problem]="problem()" field="password" id="err-pw" />
            <app-field-error [problem]="problem()" field="token" id="err-token" />
          </label>
          <button type="submit">Change password</button>
        </form>
      }
    </main>
  `,
})
export class ResetPasswordPage {
  private readonly http = inject(HttpClient);
  readonly uid = input<string>();
  readonly token = input<string>();
  protected readonly done = signal(false);
  protected readonly problem = signal<Problem | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({ newPassword: '' });

  async reset(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/staff/password/reset', { userId: this.uid(), token: this.token(), ...this.form.getRawValue() }));
      this.done.set(true);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
