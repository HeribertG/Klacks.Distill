// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { RefreshButtonComponent } from './refresh-button.component';

describe('RefreshButtonComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({ imports: [RefreshButtonComponent] });
    const fixture = TestBed.createComponent(RefreshButtonComponent);
    fixture.componentRef.setInput('ariaLabel', 'Reload');
    fixture.detectChanges();
    return { fixture, button: (fixture.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement };
  };

  it('emits clicked and carries the given accessible label', () => {
    const { fixture, button } = create();
    const clicked = vi.fn();
    fixture.componentInstance.clicked.subscribe(clicked);

    button.click();

    expect(button.getAttribute('aria-label')).toBe('Reload');
    expect(clicked).toHaveBeenCalledTimes(1);
  });

  it('is disabled and shows the spinner while loading', () => {
    const { fixture, button } = create();

    fixture.componentRef.setInput('isLoading', true);
    fixture.detectChanges();

    expect(button.disabled).toBe(true);
    expect(button.querySelector('.spinner-border')).not.toBeNull();
  });
});
