// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { ConfirmDialogComponent } from './confirm-dialog.component';

describe('ConfirmDialogComponent', () => {
  const create = () => {
    const activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ConfirmDialogComponent],
      providers: [
        { provide: NgbActiveModal, useValue: activeModal },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(ConfirmDialogComponent);
    fixture.componentInstance.configure({ titleKey: 'common.delete', message: 'Delete this mailbox?', confirmKey: 'common.delete' });
    fixture.detectChanges();
    return { activeModal, host: fixture.nativeElement as HTMLElement };
  };

  it('shows the translated title and the given message after configure()', () => {
    const { host } = create();

    expect(host.querySelector('.modal-title')?.textContent).toBe('Delete');
    expect(host.querySelector('.modal-body p')?.textContent).toBe('Delete this mailbox?');
  });

  it('closes with true on confirm', () => {
    const { activeModal, host } = create();

    (host.querySelector('.btn-danger') as HTMLButtonElement).click();

    expect(activeModal.close).toHaveBeenCalledWith(true);
    expect(activeModal.dismiss).not.toHaveBeenCalled();
  });

  it('dismisses on cancel', () => {
    const { activeModal, host } = create();

    (host.querySelector('.cancel-btn') as HTMLButtonElement).click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(activeModal.close).not.toHaveBeenCalled();
  });
});
