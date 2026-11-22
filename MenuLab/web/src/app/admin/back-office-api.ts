import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Brand, CapabilityPage, CapabilityValue, LocaleSettings, Location, LocationType, Table } from '../shared/models';

export interface StaffAssignment { id: string; staffUserId: string; email: string | null; role: string; scopeType: string; scopeId: string; canRemove: boolean }
export interface Invitation { id: string; email: string; role: string; scopeType: string; scopeId: string; expiresAt: string; isExpired: boolean }
export interface Passkey { id: string; name: string | null; createdAt: string }

/** Typed calls to the back-office API under /api/orgs/{orgId}. */
@Injectable({ providedIn: 'root' })
export class BackOfficeApi {
  private readonly http = inject(HttpClient);

  private url(orgId: string, path = ''): string {
    return `/api/orgs/${orgId}${path}`;
  }

  brands(orgId: string) { return firstValueFrom(this.http.get<Brand[]>(this.url(orgId, '/brands'))); }
  brand(orgId: string, id: string) { return firstValueFrom(this.http.get<Brand>(this.url(orgId, `/brands/${id}`))); }
  createBrand(orgId: string, name: string, localeDefaults: LocaleSettings) {
    return firstValueFrom(this.http.post<Brand>(this.url(orgId, '/brands'), { name, localeDefaults }));
  }
  updateBrand(orgId: string, id: string, name: string, localeDefaults: LocaleSettings) {
    return firstValueFrom(this.http.put<Brand>(this.url(orgId, `/brands/${id}`), { name, localeDefaults }));
  }
  setBrandActive(orgId: string, id: string, active: boolean) {
    return firstValueFrom(this.http.post(this.url(orgId, `/brands/${id}/${active ? 'reactivate' : 'deactivate'}`), {}));
  }

  locations(orgId: string, brandId?: string) {
    return firstValueFrom(this.http.get<Location[]>(this.url(orgId, '/locations'), { params: brandId ? { brandId } : {} }));
  }
  location(orgId: string, id: string) { return firstValueFrom(this.http.get<Location>(this.url(orgId, `/locations/${id}`))); }
  createLocation(orgId: string, brandId: string, input: { name: string; type: LocationType; slug?: string }) {
    return firstValueFrom(this.http.post<Location>(this.url(orgId, `/brands/${brandId}/locations`), input));
  }
  updateLocation(orgId: string, id: string, input: { name: string; type: LocationType; slug: string; locale: LocaleSettings }) {
    return firstValueFrom(this.http.put<Location>(this.url(orgId, `/locations/${id}`), input));
  }
  setLocationActive(orgId: string, id: string, active: boolean) {
    return firstValueFrom(this.http.post(this.url(orgId, `/locations/${id}/${active ? 'reactivate' : 'deactivate'}`), {}));
  }

  tables(orgId: string, locationId: string) { return firstValueFrom(this.http.get<Table[]>(this.url(orgId, `/locations/${locationId}/tables`))); }
  createTable(orgId: string, locationId: string, label: string) {
    return firstValueFrom(this.http.post<Table>(this.url(orgId, `/locations/${locationId}/tables`), { label }));
  }
  deleteTable(orgId: string, locationId: string, tableId: string) {
    return firstValueFrom(this.http.delete(this.url(orgId, `/locations/${locationId}/tables/${tableId}`)));
  }

  capabilities(orgId: string, level: string, scopeId: string) {
    return firstValueFrom(this.http.get<CapabilityPage>(this.capabilityUrl(orgId, level, scopeId)));
  }
  setCapability(orgId: string, level: string, scopeId: string, key: string, value: CapabilityValue | null, locked: boolean) {
    return firstValueFrom(this.http.put(`${this.capabilityUrl(orgId, level, scopeId)}/${key}`, { value, locked }));
  }
  private capabilityUrl(orgId: string, level: string, scopeId: string): string {
    return level === 'organization' ? this.url(orgId, '/capabilities') : this.url(orgId, `/${level === 'brand' ? 'brands' : 'locations'}/${scopeId}/capabilities`);
  }

  staff(orgId: string) { return firstValueFrom(this.http.get<StaffAssignment[]>(this.url(orgId, '/staff'))); }
  removeAssignment(orgId: string, id: string) { return firstValueFrom(this.http.delete(this.url(orgId, `/role-assignments/${id}`))); }
  invitations(orgId: string) { return firstValueFrom(this.http.get<Invitation[]>(this.url(orgId, '/invitations'))); }
  invite(orgId: string, email: string, role: string, scopeId: string | null) {
    return firstValueFrom(this.http.post<Invitation>(this.url(orgId, '/invitations'), { email, role, scopeId }));
  }

  passkeys() { return firstValueFrom(this.http.get<Passkey[]>('/api/auth/staff/passkeys')); }
  passkeyCreationOptions() { return firstValueFrom(this.http.post('/api/auth/staff/passkeys/creation-options', {}, { responseType: 'text' })); }
  addPasskey(credentialJson: string, name: string) { return firstValueFrom(this.http.post<Passkey>('/api/auth/staff/passkeys', { credentialJson, name })); }
  removePasskey(id: string) { return firstValueFrom(this.http.delete(`/api/auth/staff/passkeys/${id}`)); }
}
