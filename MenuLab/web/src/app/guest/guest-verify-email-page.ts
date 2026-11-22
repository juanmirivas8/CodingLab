import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-guest-verify-email-page',
  template: `
    <main>
      <h1>Email verification</h1>
      @switch (state()) {
        @case ('working') { <p role="status">Verifying…</p> }
        @case ('done') { <p class="ok" role="status">Your email is verified. You can close this page.</p> }
        @case ('failed') { <p class="error" role="alert">This link is invalid or has expired.</p> }
      }
    </main>
  `,
})
export class GuestVerifyEmailPage implements OnInit {
  private readonly http = inject(HttpClient);
  readonly uid = input<string>();
  readonly token = input<string>();
  protected readonly state = signal<'working' | 'done' | 'failed'>('working');

  async ngOnInit(): Promise<void> {
    try {
      await firstValueFrom(this.http.get('/api/antiforgery'));
      await firstValueFrom(this.http.post('/api/auth/guest/email/confirm', { userId: this.uid(), token: this.token() }));
      this.state.set('done');
    } catch {
      this.state.set('failed');
    }
  }
}
