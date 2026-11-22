import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-landing-page',
  imports: [RouterLink],
  template: `
    <main>
      <h1>MenuLab</h1>
      <p>Publish and manage your menus, from a single bar to a restaurant group, and decide what your guests can do.</p>
      <nav aria-label="Get started">
        <ul>
          <li><a routerLink="/signup">Sign up your business</a></li>
          <li><a routerLink="/admin/signin">Staff sign-in</a></li>
        </ul>
      </nav>
    </main>
  `,
})
export class LandingPage {}
