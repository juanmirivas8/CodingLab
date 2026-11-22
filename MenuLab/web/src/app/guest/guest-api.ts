import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LocaleSettings } from '../shared/models';

export interface GuestSignInMethod { key: string; provider: string | null }

export interface GuestLocation {
  locationId: string;
  slug: string;
  locationName: string;
  brandName: string;
  type: string;
  locale: LocaleSettings;
  table: { id: string; label: string } | null;
  access: { anonymousAccess: boolean; signInMethods: GuestSignInMethod[]; viewMenu: boolean };
}

export interface GuestSession { id: string; locationId: string; tableId: string | null; isNew: boolean; signedIn: boolean }

@Injectable({ providedIn: 'root' })
export class GuestApi {
  private readonly http = inject(HttpClient);

  location(slug: string, table?: string) {
    return this.http.get<GuestLocation>(`/api/guest/${encodeURIComponent(slug)}`, { params: table ? { table } : {} });
  }

  startSession(slug: string, table?: string) {
    return firstValueFrom(this.http.post<{ session: GuestSession; location: GuestLocation }>(`/api/guest/${encodeURIComponent(slug)}/session`, { table: table ?? null }));
  }

  register(email: string, password: string, slug: string) {
    return firstValueFrom(this.http.post('/api/auth/guest/register', { email, password, slug }));
  }

  signIn(email: string, password: string, slug: string) {
    return firstValueFrom(this.http.post('/api/auth/guest/signin', { email, password, slug }));
  }

  signOut() {
    return firstValueFrom(this.http.post('/api/auth/guest/signout', {}));
  }

  antiforgery() {
    return firstValueFrom(this.http.get('/api/antiforgery'));
  }
}
