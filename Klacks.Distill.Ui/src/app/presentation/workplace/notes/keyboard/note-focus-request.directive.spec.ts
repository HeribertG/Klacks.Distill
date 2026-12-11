// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteFocusRequestService } from '../../../../application/notes/note-focus-request.service';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { settle } from '../../../../testing/dom.testing';
import { noteOf } from '../../../../testing/note.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ToastService } from '../../../toast/toast.service';
import { NoteFocusRequestDirective } from './note-focus-request.directive';

@Component({
  imports: [NoteFocusRequestDirective],
  template: `
    <div [appNoteFocusRequest]="notes()" [loading]="loading()">
      @for (note of notes(); track note.messageRefId) {
        <article tabindex="-1" [attr.data-note-id]="note.messageRefId"></article>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class HostComponent {
  readonly notes = signal<readonly NoteListItem[]>([]);
  readonly loading = signal(true);
}

describe('NoteFocusRequestDirective', () => {
  let fixture: ComponentFixture<HostComponent>;
  let requests: NoteFocusRequestService;

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [englishTranslation()] });
    useEnglish();
    requests = TestBed.inject(NoteFocusRequestService);
    fixture = TestBed.createComponent(HostComponent);
    await settle(fixture);
  });

  it('waits for the loaded list, then focuses the requested card and clears the request', async () => {
    requests.request('b');
    await settle(fixture);
    expect(requests.pending()).toBe('b');

    fixture.componentInstance.notes.set([noteOf({ messageRefId: 'a' }), noteOf({ messageRefId: 'b' })]);
    fixture.componentInstance.loading.set(false);
    await settle(fixture);

    expect(document.activeElement?.getAttribute('data-note-id')).toBe('b');
    expect(requests.pending()).toBeNull();
  });

  it('says so in a toast and clears the request when the loaded list does not hold the note', async () => {
    const error = vi.spyOn(TestBed.inject(ToastService), 'showError');
    fixture.componentInstance.notes.set([noteOf({ messageRefId: 'a' })]);
    fixture.componentInstance.loading.set(false);
    await settle(fixture);

    requests.request('z');
    await settle(fixture);

    expect(error).toHaveBeenCalledTimes(1);
    expect(requests.pending()).toBeNull();
  });

  it('says so too when the loaded list is empty', async () => {
    const error = vi.spyOn(TestBed.inject(ToastService), 'showError');
    requests.request('z');
    fixture.componentInstance.loading.set(false);
    await settle(fixture);

    expect(error).toHaveBeenCalledTimes(1);
    expect(requests.pending()).toBeNull();
  });

  it('drops a waiting request when the list goes away, so it never fires on a later visit', async () => {
    requests.request('b');
    await settle(fixture);

    fixture.destroy();

    expect(requests.pending()).toBeNull();
  });
});
