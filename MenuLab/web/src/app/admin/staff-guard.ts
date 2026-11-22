import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { StaffSession } from '../shared/staff-session';

// inject() must run before the first await: after it, the guard is no longer in an injection context.

/** Back-office routes need a staff sign-in; otherwise go to the sign-in page. */
export const staffGuard: CanActivateFn = async () => {
  const session = inject(StaffSession);
  const router = inject(Router);
  const me = session.me() ?? (await session.load());
  return me ? true : router.parseUrl('/admin/signin');
};

/** Platform administration needs the Platform Admin role. */
export const platformAdminGuard: CanActivateFn = async () => {
  const session = inject(StaffSession);
  const router = inject(Router);
  const me = session.me() ?? (await session.load());
  return me?.isPlatformAdmin ? true : router.parseUrl('/admin');
};
