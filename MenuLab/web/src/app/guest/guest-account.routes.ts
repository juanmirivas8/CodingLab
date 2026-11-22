import { Routes } from '@angular/router';

/** Targets of guest emails (verification, password reset). */
export const guestAccountRoutes: Routes = [
  { path: 'verify-email', loadComponent: () => import('./guest-verify-email-page').then((m) => m.GuestVerifyEmailPage) },
  { path: 'reset-password', loadComponent: () => import('./guest-reset-password-page').then((m) => m.GuestResetPasswordPage) },
];
