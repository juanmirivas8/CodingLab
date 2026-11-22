import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { StaffMe } from './models';

export type SignInStatus = 'signedIn' | 'twoFactorRequired';

/** The signed-in staff member and the organization currently being worked in. */
@Injectable({ providedIn: 'root' })
export class StaffSession {
  private readonly http = inject(HttpClient);

  readonly me = signal<StaffMe | null | undefined>(undefined); // undefined = not loaded yet
  readonly currentOrgId = signal<string | null>(null);
  readonly currentOrg = computed(() => this.me()?.organizations.find((o) => o.id === this.currentOrgId()) ?? null);

  /** Loads the session; resolves to null when not signed in as staff. */
  async load(): Promise<StaffMe | null> {
    try {
      const me = await firstValueFrom(this.http.get<StaffMe>('/api/auth/staff/me'));
      this.me.set(me);
      if (!me.organizations.some((o) => o.id === this.currentOrgId())) {
        this.currentOrgId.set(me.organizations[0]?.id ?? null);
      }
      return me;
    } catch {
      this.me.set(null);
      return null;
    }
  }

  async signIn(email: string, password: string): Promise<SignInStatus> {
    const result = await firstValueFrom(this.http.post<{ status: SignInStatus }>('/api/auth/staff/signin', { email, password }));
    await this.refreshAntiforgery();
    return result.status;
  }

  async signInTwoFactor(code: string, isRecoveryCode: boolean): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/staff/signin/2fa', { code, isRecoveryCode }));
    await this.refreshAntiforgery();
  }

  async signOut(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/staff/signout', {}));
    this.me.set(null);
    this.currentOrgId.set(null);
  }

  /** Fetches a fresh XSRF-TOKEN cookie (Angular echoes it as X-XSRF-TOKEN on unsafe requests). */
  refreshAntiforgery(): Promise<unknown> {
    return firstValueFrom(this.http.get('/api/antiforgery'));
  }
}
