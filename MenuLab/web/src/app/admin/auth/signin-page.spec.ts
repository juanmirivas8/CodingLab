import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { SigninPage } from './signin-page';

describe('SigninPage', () => {
  let http: HttpTestingController;

  async function render(providers: string[] = []) {
    await TestBed.configureTestingModule({ imports: [SigninPage], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SigninPage);
    fixture.detectChanges();
    http.expectOne('/api/auth/providers').flush({ staff: providers, guest: [] });
    await fixture.whenStable();
    return fixture;
  }

  const flushAsync = () => new Promise((resolve) => setTimeout(resolve));

  it('shows a button for each configured provider only', async () => {
    const fixture = await render(['Google']);
    const text = (fixture.nativeElement as HTMLElement).textContent;
    expect(text).toContain('Sign in with Google');
    expect(text).not.toContain('Sign in with Microsoft');
  });

  it('asks for the authenticator code when two-factor authentication is required', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    fixture.componentInstance['passwordForm'].setValue({ email: 'owner@example.test', password: 'a long password' });

    const signIn = fixture.componentInstance.signIn();
    http.expectOne('/api/auth/staff/signin').flush({ status: 'twoFactorRequired' });
    await flushAsync();
    http.expectOne('/api/antiforgery').flush(null);
    await signIn;
    await fixture.whenStable();

    expect(element.textContent).toContain('authenticator app');
    expect(element.querySelector('input[autocomplete=one-time-code]')).toBeTruthy();
  });

  it('shows the same failure message the API gives', async () => {
    const fixture = await render();
    const signIn = fixture.componentInstance.signIn();
    http.expectOne('/api/auth/staff/signin').flush(
      { title: 'Sign-in failed. Check your email and password, or try again later.', code: 'sign_in_failed' },
      { status: 401, statusText: 'Unauthorized' });
    await signIn;
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role=alert]')?.textContent).toContain('Sign-in failed');
  });

  it('enters the back office after a password sign-in', async () => {
    const fixture = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    const signIn = fixture.componentInstance.signIn();
    http.expectOne('/api/auth/staff/signin').flush({ status: 'signedIn' });
    await flushAsync();
    http.expectOne('/api/antiforgery').flush(null);
    await flushAsync();
    http.expectOne('/api/auth/staff/me').flush({ id: '1', email: 'a', emailConfirmed: true, twoFactorEnabled: false, isPlatformAdmin: false, organizations: [] });
    await signIn;

    expect(navigate).toHaveBeenCalledWith('/admin');
  });
});
