// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, inject, Injector, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../application/session/session.service';
import { modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../testing/real-modal.testing';
import { openGuardedDialog } from './open-guarded-dialog.helper';

@Component({
  selector: 'app-test-dialog',
  template: '<h2 id="test-dialog-title">Test dialog</h2>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class TestDialogComponent {
  readonly activeModal = inject(NgbActiveModal);
  readonly busy = signal(false);
  readonly label = signal('');
}

@Component({
  selector: 'app-test-opener',
  template: '',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class TestOpenerComponent {
  readonly modal = inject(NgbModal);
  readonly injector = inject(Injector);
}

describe('openGuardedDialog', () => {
  let fixture: ComponentFixture<TestOpenerComponent>;

  const create = (): void => {
    TestBed.configureTestingModule({
      imports: [TestOpenerComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), noAnimationProvider],
    });
    fixture = TestBed.createComponent(TestOpenerComponent);
    fixture.detectChanges();
  };

  const open = async (extra: { canLeave?: (dialog: TestDialogComponent) => boolean; dismissWhenOwnerEnds?: boolean } = {}): Promise<NgbModalRef> => {
    const opener = fixture.componentInstance;
    const ref = openGuardedDialog(opener.modal, TestDialogComponent, {
      injector: opener.injector,
      titleId: 'test-dialog-title',
      configure: (dialog) => dialog.label.set('configured'),
      ...extra,
    });
    await renderAll(fixture);
    return ref;
  };
  const dialogOf = (ref: NgbModalRef): TestDialogComponent => ref.componentInstance as TestDialogComponent;

  beforeEach(() => create());

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    TestBed.resetTestingModule();
  });

  it('names the dialog by its title and hands the inputs over', async () => {
    const ref = await open();

    expect(modalAccessibleName()).toBe('Test dialog');
    expect(dialogOf(ref).label()).toBe('configured');
  });

  it('closes with Esc while the dialog is not busy', async () => {
    await open();

    await pressEscapeInModal(fixture);

    expect(modalIsOpen()).toBe(false);
  });

  it('refuses Esc and a dismiss while the dialog is busy', async () => {
    const ref = await open();
    dialogOf(ref).busy.set(true);

    await pressEscapeInModal(fixture);
    ref.dismiss();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(true);
  });

  it('asks canLeave instead of busy when the opener gives one', async () => {
    const canLeave = vi.fn(() => false);
    await open({ canLeave });

    await pressEscapeInModal(fixture);

    expect(canLeave).toHaveBeenCalled();
    expect(modalIsOpen()).toBe(true);
  });

  it('lets the dismiss through once the session has ended, also while busy', async () => {
    const ref = await open();
    dialogOf(ref).busy.set(true);
    TestBed.inject(SessionService).markSignedOut();

    TestBed.inject(NgbModal).dismissAll();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
  });

  it('dismisses the dialog when the opener ends, also while busy', async () => {
    const ref = await open();
    dialogOf(ref).busy.set(true);
    const dismissed = vi.fn();
    ref.result.then(undefined, dismissed);

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    expect(dismissed).toHaveBeenCalled();
  });

  it('only lets the dismiss through after the opener ended when the dialog closes itself', async () => {
    const ref = await open({ dismissWhenOwnerEnds: false });
    dialogOf(ref).busy.set(true);

    fixture.destroy();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(true);

    dialogOf(ref).activeModal.dismiss();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
  });

  it('no longer watches the opener once the dialog is closed', async () => {
    const ref = await open();
    ref.close();
    await renderAll(fixture);
    const second = await open();

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    await expect(second.result).rejects.toBeUndefined();
  });
});
