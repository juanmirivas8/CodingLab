import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Problem, toProblem } from '../../shared/problem';

interface PlatformOrganization { id: string; name: string; isSuspended: boolean; isOwnerVerified: boolean; createdAt: string; suspendedAt: string | null }

/** Platform Admin: every Organization, with suspend and reinstate. */
@Component({
  selector: 'app-platform-page',
  template: `
    <main>
      <h1>Organizations</h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
      <table>
        <thead><tr><th scope="col">Name</th><th scope="col">Status</th><th scope="col"><span class="sr-only">Actions</span></th></tr></thead>
        <tbody>
          @for (org of organizations(); track org.id) {
            <tr>
              <td>{{ org.name }}</td>
              <td>{{ org.isSuspended ? 'Suspended since ' + org.suspendedAt?.slice(0, 10) : org.isOwnerVerified ? 'Active' : 'Awaiting owner verification' }}</td>
              <td>
                @if (org.isSuspended) {
                  <button type="button" (click)="change(org, 'reinstate')" [attr.aria-label]="'Reinstate ' + org.name">Reinstate</button>
                } @else {
                  <button type="button" class="danger" (click)="change(org, 'suspend')" [attr.aria-label]="'Suspend ' + org.name">Suspend</button>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    </main>
  `,
})
export class PlatformPage implements OnInit {
  private readonly http = inject(HttpClient);
  protected readonly organizations = signal<PlatformOrganization[]>([]);
  protected readonly problem = signal<Problem | null>(null);

  ngOnInit(): void {
    void this.load();
  }

  async change(org: PlatformOrganization, action: 'suspend' | 'reinstate'): Promise<void> {
    this.problem.set(null);
    try {
      await firstValueFrom(this.http.post(`/api/platform/organizations/${org.id}/${action}`, {}));
      await this.load();
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }

  private async load(): Promise<void> {
    this.organizations.set(await firstValueFrom(this.http.get<PlatformOrganization[]>('/api/platform/organizations')));
  }
}
