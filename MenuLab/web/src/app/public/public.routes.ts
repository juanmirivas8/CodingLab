import { Routes } from '@angular/router';

export const publicRoutes: Routes = [
  { path: '', loadComponent: () => import('./landing-page').then((m) => m.LandingPage) },
  { path: 'signup', loadComponent: () => import('./signup-page').then((m) => m.SignupPage), title: 'Sign up — MenuLab' },
];
