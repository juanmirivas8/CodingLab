import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PlatformPage } from './platform-page';

describe('PlatformPage', () => {
  it('lists organizations and suspends one', async () => {
    await TestBed.configureTestingModule({ imports: [PlatformPage], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(PlatformPage);
    fixture.detectChanges();
    http.expectOne('/api/platform/organizations').flush([{ id: 'o1', name: 'Grupo Roma', isSuspended: false, isOwnerVerified: true, createdAt: '2026-11-01', suspendedAt: null }]);
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('Grupo Roma');
    expect(element.textContent).toContain('Active');

    (element.querySelector('button[aria-label="Suspend Grupo Roma"]') as HTMLButtonElement).click();
    http.expectOne('/api/platform/organizations/o1/suspend').flush(null);
    await new Promise((resolve) => setTimeout(resolve));
    http.expectOne('/api/platform/organizations').flush([{ id: 'o1', name: 'Grupo Roma', isSuspended: true, isOwnerVerified: true, createdAt: '2026-11-01', suspendedAt: '2026-11-22T10:00:00Z' }]);
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();

    expect(element.textContent).toContain('Suspended since 2026-11-22');
    expect(element.querySelector('button[aria-label="Reinstate Grupo Roma"]')).toBeTruthy();
  });
});
