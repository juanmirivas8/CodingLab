import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { platformAdminGuard, staffGuard } from './staff-guard';

describe('staff guards', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
  });

  const run = (guard: typeof staffGuard) =>
    TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot)) as Promise<boolean | UrlTree>;

  const me = (isPlatformAdmin: boolean) => ({ id: '1', email: 'a@b.c', emailConfirmed: true, twoFactorEnabled: false, isPlatformAdmin, organizations: [] });

  it('sends visitors without a staff session to the sign-in page', async () => {
    const result = run(staffGuard);
    TestBed.inject(HttpTestingController).expectOne('/api/auth/staff/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(String(await result)).toBe('/admin/signin');
  });

  it('lets signed-in staff through', async () => {
    const result = run(staffGuard);
    TestBed.inject(HttpTestingController).expectOne('/api/auth/staff/me').flush(me(false));
    expect(await result).toBe(true);
  });

  it('keeps non platform admins out of platform administration', async () => {
    const result = run(platformAdminGuard);
    TestBed.inject(HttpTestingController).expectOne('/api/auth/staff/me').flush(me(false));
    expect(String(await result)).toBe('/admin');
  });
});
