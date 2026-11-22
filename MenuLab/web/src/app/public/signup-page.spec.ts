import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { SignupPage } from './signup-page';

describe('SignupPage', () => {
  let http: HttpTestingController;

  async function render() {
    await TestBed.configureTestingModule({
      imports: [SignupPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SignupPage);
    await fixture.whenStable();
    http.expectOne('/api/auth/providers').flush({ staff: ['Google'], guest: [] });
    await fixture.whenStable();
    return fixture;
  }

  it('hides brand and location names for a single venue, and shows them otherwise', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).not.toContain('First brand name');

    (element.querySelector('input[type=checkbox]') as HTMLInputElement).click();
    await fixture.whenStable();

    expect(element.textContent).toContain('First brand name');
    expect(element.textContent).toContain('First location name');
  });

  it('offers sign-up with configured providers only', async () => {
    const fixture = await render();
    const links = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a')).map((a) => a.textContent?.trim());
    expect(links).toEqual(['Sign up with Google']);
  });

  it('sends the sign-up and shows field-level errors from the API', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    fixture.componentInstance['form'].patchValue({ organizationName: '', currency: 'EURO', ownerEmail: 'me@example.test', ownerPassword: 'long enough password' });

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    const request = http.expectOne('/api/signup');
    expect(request.request.body.singleVenue).toBe(true);
    expect(request.request.body.locale.supportedLanguages).toEqual(['es', 'en']);
    request.flush(
      { title: 'One or more fields are invalid.', errors: { organizationName: ['This field is required.'], 'locale.currency': ["'EURO' is not a valid ISO 4217 currency code."] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(element.querySelector('#err-org')?.textContent).toContain('required');
    expect(element.querySelector('#err-currency')?.textContent).toContain('ISO 4217');
  });

  it('goes to the back office after a successful sign-up', async () => {
    const fixture = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture.componentInstance['form'].patchValue({ organizationName: 'Bar Pepe', ownerEmail: 'me@example.test', ownerPassword: 'long enough password' });

    const done = fixture.componentInstance.submit();
    http.expectOne('/api/signup').flush({ organizationId: 'x' }, { status: 201, statusText: 'Created' });
    await Promise.resolve();
    http.expectOne('/api/antiforgery').flush(null);
    await done;

    expect(navigate).toHaveBeenCalledWith('/admin');
  });
});
