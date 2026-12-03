// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantActionCard } from '../../../domain/models/assistant/assistant-action-card.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantActionCardComponent } from './assistant-action-card.component';

const pending: AssistantActionCard = {
  pendingId: 'p-1',
  logId: null,
  kind: 'DailyTokenLimit',
  state: 'pending',
  count: 0,
  notes: [],
  value: '0',
  before: '40000',
  canUndo: false,
};

describe('AssistantActionCardComponent', () => {
  let fixture: ComponentFixture<AssistantActionCardComponent>;

  const render = async (card: AssistantActionCard, busy = false): Promise<HTMLElement> => {
    fixture.componentRef.setInput('card', card);
    fixture.componentRef.setInput('busy', busy);
    await settle(fixture);
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [AssistantActionCardComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(AssistantActionCardComponent);
  });

  it('shows a waiting token limit of 0 as AI off with confirm and cancel as icons with labels, and no undo', async () => {
    const element = await render(pending);

    expect(textOf(element.querySelector('.action-text'))).toBe('AI off: daily limit 0 tokens (was 40000)');
    expect(textOf(element.querySelector('.action-state'))).toBe('Waiting for your confirmation (5 minutes)');
    expect(element.querySelector('.action-confirm')?.getAttribute('aria-label')).toBe('Carry out');
    expect(element.querySelector('.action-cancel')?.getAttribute('aria-label')).toBe('Discard');
    expect(textOf(element.querySelector('.action-confirm'))).toBe('');
    expect(element.querySelector('.action-undo')).toBeNull();
  });

  it('emits confirm and cancel, and disables them while busy', async () => {
    const confirmed = vi.fn();
    const cancelled = vi.fn();
    fixture.componentInstance.confirmed.subscribe(confirmed);
    fixture.componentInstance.cancelled.subscribe(cancelled);
    const element = await render(pending);

    (element.querySelector('.action-confirm') as HTMLButtonElement).click();
    (element.querySelector('.action-cancel') as HTMLButtonElement).click();
    expect(confirmed).toHaveBeenCalledTimes(1);
    expect(cancelled).toHaveBeenCalledTimes(1);

    await render(pending, true);
    expect((element.querySelector('.action-confirm') as HTMLButtonElement).disabled).toBe(true);
  });

  it('lists the topics Distill read and offers undo for an executed action', async () => {
    const undone = vi.fn();
    fixture.componentInstance.undone.subscribe(undone);
    const element = await render({
      ...pending,
      kind: 'NotesKeptOpen',
      value: 'true',
      count: 1,
      state: 'executed',
      logId: 'l-1',
      canUndo: true,
      notes: [{ id: 'n', topic: 'Invoice <b>March</b>' }],
    });

    expect(textOf(element.querySelector('.action-text'))).toBe('Keep 1 note(s) open');
    expect(textOf(element.querySelector('.action-notes'))).toBe('Invoice <b>March</b>');
    expect(element.querySelector('.action-notes b')).toBeNull();
    expect(element.querySelector('.action-confirm')).toBeNull();
    (element.querySelector('.action-undo') as HTMLButtonElement).click();
    expect(undone).toHaveBeenCalledTimes(1);
  });
});
