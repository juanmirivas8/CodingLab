import { Component, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Problem, toProblem } from '../shared/problem';
import { GuestApi, GuestSignInMethod } from './guest-api';

/** Sign-in options for guests at a Location, limited to the methods its effective capabilities allow. */
@Component({
  selector: 'app-guest-sign-in',
  imports: [ReactiveFormsModule],
  template: `
    <section aria-labelledby="guest-sign-in-title">
      <h2 id="guest-sign-in-title">Sign in</h2>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
      <div class="row">
        @for (method of providerMethods(); track method.key) {
          <a [href]="externalUrl(method.provider!)">Continue with {{ method.provider }}</a>
        }
      </div>
      @if (allowsEmail()) {
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label>Email <input type="email" formControlName="email" autocomplete="email" /></label>
          <label>Password (at least 12 characters) <input type="password" formControlName="password" autocomplete="current-password" /></label>
          <div class="row">
            <button type="submit">Sign in</button>
            <button type="button" class="secondary" (click)="submit(true)">Create an account</button>
          </div>
        </form>
      }
      @if (methods().length === 0) {
        <p class="muted">No sign-in methods are available here.</p>
      }
    </section>
  `,
})
export class GuestSignIn {
  private readonly api = inject(GuestApi);
  readonly slug = input.required<string>();
  readonly table = input<string>();
  readonly methods = input.required<GuestSignInMethod[]>();
  readonly signedIn = output<void>();

  protected readonly problem = signal<Problem | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({ email: '', password: '' });

  protected providerMethods(): GuestSignInMethod[] {
    return this.methods().filter((m) => m.provider !== null);
  }

  protected allowsEmail(): boolean {
    return this.methods().some((m) => m.key === 'email-password-sign-in');
  }

  protected externalUrl(provider: string): string {
    const params = new URLSearchParams({ slug: this.slug() });
    if (this.table()) params.set('table', this.table()!);
    return `/api/auth/guest/external/${provider}?${params}`;
  }

  async submit(register = false): Promise<void> {
    const { email, password } = this.form.getRawValue();
    this.problem.set(null);
    try {
      await (register ? this.api.register(email, password, this.slug()) : this.api.signIn(email, password, this.slug()));
      await this.api.antiforgery();
      this.signedIn.emit();
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
