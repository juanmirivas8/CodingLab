import { Component, effect, inject, input, signal } from '@angular/core';
import { Capability, CapabilityPage, CapabilityValue } from '../../shared/models';
import { Problem, toProblem } from '../../shared/problem';
import { BackOfficeApi } from '../back-office-api';

/**
 * Guest capabilities of one level (organization, brand or location): each capability's effective value, the level it
 * comes from and whether it is locked (and by whom). Controls are disabled when a higher level locks the capability.
 */
@Component({
  selector: 'app-capabilities-page',
  template: `
    <main>
      <h1>Guest capabilities <span class="muted">({{ level() }})</span></h1>
      @if (problem(); as p) { <p class="error" role="alert">{{ p.title }}</p> }
      @if (page(); as pg) {
        <table>
          <thead>
            <tr><th scope="col">Capability</th><th scope="col">Effective</th><th scope="col">Comes from</th><th scope="col">This level</th>@if (pg.canLock) { <th scope="col">Lock</th> }</tr>
          </thead>
          <tbody>
            @for (c of pg.capabilities; track c.key) {
              <tr [attr.data-key]="c.key">
                <td><strong>{{ c.description }}</strong><br /><span class="muted">{{ c.key }}</span></td>
                <td>{{ c.effective === 'On' ? 'On' : 'Off' }}</td>
                <td>
                  {{ explain(c) }}
                  @if (c.lockedBy) { <span class="lock"> · locked{{ c.lockedByName ? ' by ' + c.lockedBy + ' ' + c.lockedByName : '' }}</span> }
                  @if (c.isSettingOverridden) { <br /><span class="muted">This level's setting ({{ c.setting }}) is overridden by the lock.</span> }
                </td>
                <td>
                  <label class="sr-only" [for]="'value-' + c.key">Setting for {{ c.description }}</label>
                  <select [id]="'value-' + c.key" [disabled]="!pg.canEdit || c.isLockedAbove" [value]="c.setting ?? 'Inherit'"
                          (change)="set(c, $any($event.target).value, c.isLocked)">
                    <option value="Inherit">Inherit</option>
                    <option value="On">On</option>
                    <option value="Off">Off</option>
                  </select>
                </td>
                @if (pg.canLock) {
                  <td>
                    <label class="row"><input type="checkbox" [checked]="c.isLocked" [disabled]="c.isLockedAbove || c.setting === null"
                           (change)="set(c, c.setting ?? 'Inherit', $any($event.target).checked)" /> Lock</label>
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      }
    </main>
  `,
})
export class CapabilitiesPage {
  private readonly api = inject(BackOfficeApi);
  readonly orgId = input.required<string>();
  readonly level = input.required<string>(); // organization | brand | location
  readonly scopeId = input.required<string>();
  protected readonly page = signal<CapabilityPage | null>(null);
  protected readonly problem = signal<Problem | null>(null);

  constructor() {
    effect(() => void this.load(this.orgId(), this.level(), this.scopeId()));
  }

  protected explain(c: Capability): string {
    return c.source === 'Platform' ? 'Platform default' : `Set by ${c.source}${c.sourceName ? ' ' + c.sourceName : ''}`;
  }

  async set(c: Capability, value: CapabilityValue | 'Inherit', locked: boolean): Promise<void> {
    this.problem.set(null);
    try {
      await this.api.setCapability(this.orgId(), this.level(), this.scopeId(), c.key, value === 'Inherit' ? null : value, value === 'Inherit' ? false : locked);
    } catch (error) {
      this.problem.set(toProblem(error));
    }
    await this.load(this.orgId(), this.level(), this.scopeId());
  }

  private async load(orgId: string, level: string, scopeId: string): Promise<void> {
    try {
      this.page.set(await this.api.capabilities(orgId, level, scopeId));
    } catch (error) {
      this.problem.set(toProblem(error));
    }
  }
}
