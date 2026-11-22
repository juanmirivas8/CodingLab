import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LocationPage } from './location-page';
import { GuestLocation } from './guest-api';

const location: GuestLocation = {
  locationId: 'l1', slug: 'roma-centro', locationName: 'Roma Centro', brandName: 'Pizza Roma', type: 'Restaurant',
  locale: { defaultLanguage: 'es', supportedLanguages: ['es'], currency: 'EUR', timeZone: 'Europe/Madrid', taxDisplayMode: 'TaxInclusive' },
  table: { id: 't1', label: '12' },
  access: { anonymousAccess: true, signInMethods: [{ key: 'email-password-sign-in', provider: null }], viewMenu: true },
};

describe('LocationPage (as rendered on the server)', () => {
  async function render(respond: (http: HttpTestingController) => void) {
    await TestBed.configureTestingModule({
      imports: [LocationPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: PLATFORM_ID, useValue: 'server' }],
    }).compileComponents();
    const fixture = TestBed.createComponent(LocationPage);
    fixture.componentRef.setInput('locationSlug', 'roma-centro');
    fixture.componentRef.setInput('tableLabel', '12');
    fixture.detectChanges();
    respond(TestBed.inject(HttpTestingController));
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders the location and table without starting a session on the server', async () => {
    const element = await render((http) => http.expectOne('/api/guest/roma-centro?table=12').flush(location));
    expect(element.querySelector('h1')?.textContent).toBe('Roma Centro');
    expect(element.textContent).toContain('Table 12');
    TestBed.inject(HttpTestingController).verify(); // no session POST during server rendering
  });

  it('shows "not yet available" before the owner has verified their email', async () => {
    const element = await render((http) =>
      http.expectOne('/api/guest/roma-centro?table=12').flush({ title: 'x', code: 'not_yet_available' }, { status: 404, statusText: 'Not Found' }));
    expect(element.querySelector('h1')?.textContent).toBe('Not yet available');
  });

  it('shows "unavailable" for deactivated or suspended locations', async () => {
    const element = await render((http) =>
      http.expectOne('/api/guest/roma-centro?table=12').flush({ title: 'x', code: 'unavailable' }, { status: 404, statusText: 'Not Found' }));
    expect(element.querySelector('h1')?.textContent).toBe('Unavailable');
  });
});
