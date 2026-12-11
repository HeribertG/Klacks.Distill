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
    <div [appNoteFocusRequest]="notes()" [loading]="loading()" (locate)="located.push($event)" #request="noteFocusRequest">
      @for (note of notes(); track note.messageRefId) {
        <article tabindex="-1" [attr.data-note-id]="note.messageRefId" [class.landed]="request.landedId() === note.messageRefId"></article>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class HostComponent {
  readonly notes = signal<readonly NoteListItem[]>([]);
  readonly loading = signal(true);
  readonly located: string[] = [];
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

  it('marks the card it jumped to, and the mark stays until another card gets the focus', async () => {
    fixture.componentInstance.notes.set([noteOf({ messageRefId: 'a' }), noteOf({ messageRefId: 'b' })]);
    fixture.componentInstance.loading.set(false);
    await settle(fixture);

    requests.request('b');
    await settle(fixture);
    expect(card('b').classList).toContain('landed');

    (document.activeElement as HTMLElement).blur();
    await settle(fixture);
    expect(card('b').classList).toContain('landed');

    card('a').focus();
    await settle(fixture);
    expect(card('b').classList).not.toContain('landed');
  });

  it('asks for the page that holds a note the shown list lacks, waits for it and then focuses the card without a toast', async () => {
    const error = vi.spyOn(TestBed.inject(ToastService), 'showError');
    const host = fixture.componentInstance;
    host.notes.set([noteOf({ messageRefId: 'a' })]);
    host.loading.set(false);
    await settle(fixture);

    requests.request('z');
    await settle(fixture);
    expect(host.located).toEqual(['z']);
    expect(requests.pending()).toBe('z');

    host.loading.set(true);
    await settle(fixture);
    host.notes.set([noteOf({ messageRefId: 'y' }), noteOf({ messageRefId: 'z' })]);
    host.loading.set(false);
    await settle(fixture);

    expect(document.activeElement?.getAttribute('data-note-id')).toBe('z');
    expect(requests.pending()).toBeNull();
    expect(error).not.toHaveBeenCalled();
    expect(host.located).toEqual(['z']);
  });

  it('says so in a toast and clears the request when the located list does not hold the note either', async () => {
    const error = vi.spyOn(TestBed.inject(ToastService), 'showError');
    const host = fixture.componentInstance;
    host.notes.set([noteOf({ messageRefId: 'a' })]);
    host.loading.set(false);
    await settle(fixture);

    requests.request('z');
    await settle(fixture);
    expect(error).not.toHaveBeenCalled();

    host.loading.set(true);
    await settle(fixture);
    host.notes.set([noteOf({ messageRefId: 'a' })]);
    host.loading.set(false);
    await settle(fixture);

    expect(error).toHaveBeenCalledTimes(1);
    expect(requests.pending()).toBeNull();
    expect(host.located).toEqual(['z']);
  });

  it('locates again when the same note is requested a second time after a toast', async () => {
    const host = fixture.componentInstance;
    host.notes.set([]);
    host.loading.set(false);
    await settle(fixture);
    requests.request('z');
    await settle(fixture);
    host.notes.set([]);
    await settle(fixture);
    host.loading.set(true);
    await settle(fixture);
    host.loading.set(false);
    await settle(fixture);
    expect(requests.pending()).toBeNull();

    requests.request('z');
    await settle(fixture);

    expect(host.located).toEqual(['z', 'z']);
  });

  const card = (id: string): HTMLElement =>
    (fixture.nativeElement as HTMLElement).querySelector(`[data-note-id="${id}"]`) as HTMLElement;

  it('drops a waiting request when the list goes away, so it never fires on a later visit', async () => {
    requests.request('b');
    await settle(fixture);

    fixture.destroy();

    expect(requests.pending()).toBeNull();
  });
});
