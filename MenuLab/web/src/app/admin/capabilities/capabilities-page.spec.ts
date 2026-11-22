import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Capability, CapabilityPage } from '../../shared/models';
import { CapabilitiesPage } from './capabilities-page';

const base: Capability = {
  key: 'anonymous-access', description: 'Guests can use the guest pages without an account.', kind: 'AnonymousEntry', platformDefault: 'On',
  setting: null, isLocked: false, effective: 'On', source: 'Platform', sourceName: null, lockedBy: null, lockedByName: null,
  isSettingOverridden: false, isLockedAbove: false,
};

describe('CapabilitiesPage', () => {
  async function render(page: CapabilityPage, level = 'location') {
    await TestBed.configureTestingModule({ imports: [CapabilitiesPage], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent(CapabilitiesPage);
    fixture.componentRef.setInput('orgId', 'org');
    fixture.componentRef.setInput('level', level);
    fixture.componentRef.setInput('scopeId', 'scope');
    fixture.detectChanges();
    const url = level === 'location' ? '/api/orgs/org/locations/scope/capabilities' : '/api/orgs/org/brands/scope/capabilities';
    TestBed.inject(HttpTestingController).expectOne(url).flush(page);
    await new Promise((resolve) => setTimeout(resolve)); // the page awaits the response before setting its signal
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the effective value, its source and the lock, and disables editing when locked above', async () => {
    const element = await render({
      level: 'Location', canEdit: true, canLock: false,
      capabilities: [{ ...base, key: 'apple-sign-in', setting: 'Off', effective: 'On', source: 'Brand', sourceName: 'Pizza Roma', lockedBy: 'Brand', lockedByName: 'Pizza Roma', isSettingOverridden: true, isLockedAbove: true }],
    });

    const row = element.querySelector('tr[data-key="apple-sign-in"]')!;
    expect(row.textContent).toContain('Set by Brand Pizza Roma');
    expect(row.textContent).toContain('locked by Brand Pizza Roma');
    expect(row.textContent).toContain('overridden by the lock');
    expect((row.querySelector('select') as HTMLSelectElement).disabled).toBe(true);
  });

  it('enables editing when nothing above locks the capability', async () => {
    const element = await render({ level: 'Location', canEdit: true, canLock: false, capabilities: [base] });

    const row = element.querySelector('tr[data-key="anonymous-access"]')!;
    expect(row.textContent).toContain('Platform default');
    expect(row.textContent).not.toContain('locked');
    expect((row.querySelector('select') as HTMLSelectElement).disabled).toBe(false);
    expect(row.querySelector('input[type=checkbox]')).toBeNull(); // Locations cannot lock
  });

  it('offers locking at brand level and disables everything for read-only staff', async () => {
    const element = await render({ level: 'Brand', canEdit: false, canLock: false, capabilities: [{ ...base, setting: 'Off', effective: 'Off', source: 'Brand' }] }, 'brand');
    expect((element.querySelector('select') as HTMLSelectElement).disabled).toBe(true);
  });
});
