// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { firstValueFrom } from 'rxjs';
import { StepUpDialogComponent } from './step-up-dialog.component';
import { StepUpDialogService } from './step-up-dialog.service';

describe('StepUpDialogService', () => {
  const openWith = (result: () => Promise<unknown>) => {
    const passkeyOnly = { set: vi.fn() };
    const open = vi.spyOn(TestBed.inject(NgbModal), 'open').mockImplementation(
      () =>
        ({
          componentInstance: { passkeyOnly },
          result: result(),
          dismiss: vi.fn(),
        }) as unknown as NgbModalRef,
    );
    return { open, passkeyOnly };
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  afterEach(() => TestBed.resetTestingModule());

  it('loads the dialog and shares one dialog and one answer between refusals that arrive while it is still loading', async () => {
    const { open, passkeyOnly } = openWith(() => Promise.resolve(true));
    const service = TestBed.inject(StepUpDialogService);

    const answers = Promise.all([firstValueFrom(service.confirm(true)), firstValueFrom(service.confirm())]);

    await expect(answers).resolves.toEqual([true, true]);
    expect(open).toHaveBeenCalledTimes(1);
    expect(open.mock.calls[0][0]).toBe(StepUpDialogComponent);
    expect(passkeyOnly.set).toHaveBeenCalledWith(true);
  });

  it('answers "not confirmed" when the dialog is cancelled, and opens a new dialog for the next refusal', async () => {
    const { open } = openWith(() => Promise.reject(new Error('dismissed')));
    const service = TestBed.inject(StepUpDialogService);

    await expect(firstValueFrom(service.confirm())).resolves.toBe(false);
    await expect(firstValueFrom(service.confirm())).resolves.toBe(false);

    expect(open).toHaveBeenCalledTimes(2);
  });
});
