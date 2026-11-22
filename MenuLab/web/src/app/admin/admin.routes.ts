import { Routes } from '@angular/router';
import { platformAdminGuard, staffGuard } from './staff-guard';

export const adminRoutes: Routes = [
  { path: 'signin', loadComponent: () => import('./auth/signin-page').then((m) => m.SigninPage), title: 'Staff sign-in — MenuLab' },
  { path: 'forgot-password', loadComponent: () => import('./auth/forgot-password-page').then((m) => m.ForgotPasswordPage) },
  { path: 'reset-password', loadComponent: () => import('./auth/reset-password-page').then((m) => m.ResetPasswordPage) },
  { path: 'verify-email', loadComponent: () => import('./auth/verify-email-page').then((m) => m.VerifyEmailPage) },
  { path: 'invitations/accept', loadComponent: () => import('./auth/accept-invitation-page').then((m) => m.AcceptInvitationPage) },
  {
    path: '',
    canActivate: [staffGuard],
    loadComponent: () => import('./shell/admin-shell').then((m) => m.AdminShell),
    children: [
      { path: '', loadComponent: () => import('./shell/admin-home-page').then((m) => m.AdminHomePage) },
      { path: 'orgs/:orgId', loadComponent: () => import('./org/organization-page').then((m) => m.OrganizationPage) },
      { path: 'orgs/:orgId/brands/:brandId', loadComponent: () => import('./org/brand-page').then((m) => m.BrandPage) },
      { path: 'orgs/:orgId/locations/:locationId', loadComponent: () => import('./org/location-page').then((m) => m.LocationPage) },
      { path: 'orgs/:orgId/capabilities/:level/:scopeId', loadComponent: () => import('./capabilities/capabilities-page').then((m) => m.CapabilitiesPage) },
      { path: 'orgs/:orgId/staff', loadComponent: () => import('./org/staff-page').then((m) => m.StaffPage) },
      { path: 'account', loadComponent: () => import('./account/account-page').then((m) => m.AccountPage) },
      { path: 'platform', canActivate: [platformAdminGuard], loadComponent: () => import('./platform/platform-page').then((m) => m.PlatformPage) },
    ],
  },
];
