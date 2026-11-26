// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(ToastService);
  });

  it('starts with no toasts', () => {
    expect(service.toasts()).toEqual([]);
  });

  it('adds a toast via show() with a unique id', () => {
    service.show('First');
    service.show('Second');

    const toasts = service.toasts();
    expect(toasts.map((t) => t.textOrTpl)).toEqual(['First', 'Second']);
    expect(toasts[0].id).not.toBe(toasts[1].id);
  });

  it('merges the options into the toast', () => {
    service.show('Styled', { classname: 'x', delay: 10 });

    expect(service.toasts()[0].classname).toBe('x');
    expect(service.toasts()[0].delay).toBe(10);
  });

  it('ignores an empty text and a duplicate text', () => {
    expect(service.show('')).toBeNull();
    service.show('Same');
    expect(service.show('Same')).toBeNull();

    expect(service.toasts().length).toBe(1);
  });

  it('showSuccess adds a green, short-lived toast with the text as given', () => {
    service.showSuccess('Gespeichert.');

    const toast = service.toasts()[0];
    expect(toast.textOrTpl).toBe('Gespeichert.');
    expect(toast.classname).toBe('bg-success text-light');
    expect(toast.delay).toBe(3000);
  });

  it('showError adds a red, longer-lived toast with the text as given', () => {
    service.showError('Failed');

    const toast = service.toasts()[0];
    expect(toast.classname).toBe('bg-danger text-light');
    expect(toast.delay).toBe(8000);
  });

  it('removes a toast and tolerates undefined', () => {
    const toast = service.show('Gone');
    service.show('Stays');

    service.remove(toast ?? undefined);
    service.remove(undefined);

    expect(service.toasts().map((t) => t.textOrTpl)).toEqual(['Stays']);
  });

  it('finds an existing toast by text', () => {
    service.show('Find me');

    expect(service.findToast('Find me')).toBe(true);
    expect(service.findToast('Not here')).toBe(false);
  });
});
