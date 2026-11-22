import { Routes } from '@angular/router';

export const guestRoutes: Routes = [
  { path: '', loadComponent: () => import('./location-page').then((m) => m.LocationPage) },
  { path: 't/:tableLabel', loadComponent: () => import('./location-page').then((m) => m.LocationPage) },
];
