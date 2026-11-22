import { Component, afterNextRender, inject } from '@angular/core';
import { NavigationEnd, NavigationError, NavigationStart, Router, RouterOutlet } from '@angular/router';
import { Telemetry } from './telemetry/telemetry';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `<router-outlet />`,
})
export class App {
  constructor() {
    const telemetry = inject(Telemetry);
    const router = inject(Router);
    // Load browser telemetry after the first render, then time client-side navigations.
    afterNextRender(() => {
      void telemetry.start().then(() => {
        let end: (() => void) | null = null;
        router.events.subscribe((event) => {
          if (event instanceof NavigationStart) end = telemetry.startNavigation(event.url);
          if (event instanceof NavigationEnd || event instanceof NavigationError) { end?.(); end = null; }
        });
      });
    });
  }
}
