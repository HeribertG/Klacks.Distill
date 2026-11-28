// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ToastService } from '../toast.service';
import { ToastHostComponent } from './toast-host.component';

describe('ToastHostComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({ imports: [ToastHostComponent] });
    const fixture = TestBed.createComponent(ToastHostComponent);
    fixture.detectChanges();
    return { fixture, service: TestBed.inject(ToastService), host: fixture.nativeElement as HTMLElement };
  };

  it('renders one toast with the text of a success message', async () => {
    const { fixture, service, host } = create();

    service.showSuccess('Gespeichert.');
    fixture.detectChanges();
    await fixture.whenStable();

    const toasts = host.querySelectorAll('ngb-toast');
    expect(toasts.length).toBe(1);
    expect(toasts[0].textContent).toContain('Gespeichert.');
  });

  it('empties the list when a toast is removed', () => {
    const { fixture, service, host } = create();
    const toast = service.show('Weg');
    fixture.detectChanges();
    expect(host.querySelectorAll('ngb-toast').length).toBe(1);

    fixture.componentInstance.remove(toast as NonNullable<typeof toast>);
    fixture.detectChanges();

    expect(service.toasts()).toEqual([]);
    expect(host.querySelectorAll('ngb-toast').length).toBe(0);
  });

  it('renders the action of a toast as a button that runs it once and removes the toast', () => {
    const { fixture, service, host } = create();
    const action = vi.fn();

    service.showAction('Erledigt.', 'Rückgängig', action, 8000);
    fixture.detectChanges();
    const button = host.querySelector('ngb-toast button.toast-action') as HTMLButtonElement;
    expect(button.textContent?.trim()).toBe('Rückgängig');
    button.click();
    fixture.detectChanges();

    expect(action).toHaveBeenCalledTimes(1);
    expect(service.toasts()).toEqual([]);
    expect(host.querySelectorAll('ngb-toast').length).toBe(0);
  });

  it('shows no button for a toast without an action', async () => {
    const { fixture, service, host } = create();

    service.showSuccess('Gespeichert.');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('button.toast-action')).toBeNull();
  });
});
