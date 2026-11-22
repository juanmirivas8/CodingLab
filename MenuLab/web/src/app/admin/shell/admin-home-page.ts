import { Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { StaffSession } from '../../shared/staff-session';

/** Entry of the back office: opens the current Organization, or explains there is none. */
@Component({
  selector: 'app-admin-home-page',
  template: `
    <main>
      <h1>Back office</h1>
      @if (!session.currentOrgId()) {
        <p>Your account has no role in any organization yet.</p>
      }
    </main>
  `,
})
export class AdminHomePage implements OnInit {
  protected readonly session = inject(StaffSession);
  private readonly router = inject(Router);

  ngOnInit(): void {
    const orgId = this.session.currentOrgId();
    if (orgId) void this.router.navigate(['/admin/orgs', orgId], { replaceUrl: true });
  }
}
