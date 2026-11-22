import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';

/** Target of the owner verification link: confirms the email so the Organization's Locations go live. */
@Component({
  selector: 'app-verify-email-page',
  imports: [RouterLink],
  template: `
    <main>
      <h1>Email verification</h1>
      @switch (state()) {
        @case ('working') { <p role="status">Verifying…</p> }
        @case ('done') { <p class="ok" role="status">Your email is verified. Your locations are now open to guests. <a routerLink="/admin">Go to the back office</a></p> }
        @case ('failed') { <p class="error" role="alert">This link is invalid or has expired.</p> }
      }
    </main>
  `,
})
export class VerifyEmailPage implements OnInit {
  private readonly http = inject(HttpClient);
  readonly uid = input<string>();
  readonly token = input<string>();
  protected readonly state = signal<'working' | 'done' | 'failed'>('working');

  async ngOnInit(): Promise<void> {
    try {
      await firstValueFrom(this.http.get('/api/antiforgery'));
      await firstValueFrom(this.http.post('/api/auth/staff/email/confirm', { userId: this.uid(), token: this.token() }));
      this.state.set('done');
    } catch {
      this.state.set('failed');
    }
  }
}
