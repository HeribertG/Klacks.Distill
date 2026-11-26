// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, ChangeDetectionStrategy, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SettingsListCardComponent } from './settings-list-card.component';

@Component({
  selector: 'app-settings-list-card-host',
  imports: [SettingsListCardComponent],
  template: `
    <app-settings-list-card [headline]="'Postfächer'" [addLabel]="'Hinzufügen'" [showAddButton]="showAdd()" (addClick)="added()">
      <div rows><span class="row-marker">row</span></div>
    </app-settings-list-card>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class HostComponent {
  readonly showAdd = signal(true);
  readonly added = vi.fn();
}

describe('SettingsListCardComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({ imports: [HostComponent] });
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  it('renders the headline and projects the rows', () => {
    const { host } = create();

    expect(host.querySelector('.container-header')?.textContent).toContain('Postfächer');
    expect(host.querySelector('.container-box .row-marker')).not.toBeNull();
  });

  it('shows an add button with the label that emits addClick', () => {
    const { fixture, host } = create();
    const button = host.querySelector('button.add-button') as HTMLButtonElement;

    button.click();

    expect(button.textContent).toContain('Hinzufügen');
    expect(fixture.componentInstance.added).toHaveBeenCalledTimes(1);
  });

  it('hides the add button when showAddButton is false', () => {
    const { fixture, host } = create();

    fixture.componentInstance.showAdd.set(false);
    fixture.detectChanges();

    expect(host.querySelector('button.add-button')).toBeNull();
  });
});
