import { Routes } from '@angular/router';

/** Route areas (D7): public (landing, sign-up), admin (back office), guest (/v/:locationSlug). */
export const routes: Routes = [
  { path: '', loadChildren: () => import('./public/public.routes').then((m) => m.publicRoutes) },
  { path: 'admin', loadChildren: () => import('./admin/admin.routes').then((m) => m.adminRoutes) },
  { path: 'v/:locationSlug', loadChildren: () => import('./guest/guest.routes').then((m) => m.guestRoutes) },
  { path: 'guest', loadChildren: () => import('./guest/guest-account.routes').then((m) => m.guestAccountRoutes) },
  { path: '**', loadComponent: () => import('./shared/not-found-page').then((m) => m.NotFoundPage) },
];
