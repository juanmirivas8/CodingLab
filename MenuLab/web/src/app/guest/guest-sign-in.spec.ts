import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { GuestSignIn } from './guest-sign-in';
import { GuestSignInMethod } from './guest-api';

describe('GuestSignIn', () => {
  async function render(methods: GuestSignInMethod[]) {
    await TestBed.configureTestingModule({ imports: [GuestSignIn], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent(GuestSignIn);
    fixture.componentRef.setInput('slug', 'roma-centro');
    fixture.componentRef.setInput('table', 'Terrace 3');
    fixture.componentRef.setInput('methods', methods);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows only the methods allowed at the location', async () => {
    const element = await render([{ key: 'google-sign-in', provider: 'Google' }]);

    const links = Array.from(element.querySelectorAll('a'));
    expect(links.map((a) => a.textContent?.trim())).toEqual(['Continue with Google']);
    expect(links[0].getAttribute('href')).toBe('/api/auth/guest/external/Google?slug=roma-centro&table=Terrace+3');
    expect(element.querySelector('form')).toBeNull(); // email and password not allowed here
    expect(element.textContent).not.toContain('Facebook');
  });

  it('shows the email form when email sign-in is allowed', async () => {
    const element = await render([{ key: 'email-password-sign-in', provider: null }]);
    expect(element.querySelector('input[type=email]')).toBeTruthy();
    expect(element.querySelectorAll('a').length).toBe(0);
  });
});
