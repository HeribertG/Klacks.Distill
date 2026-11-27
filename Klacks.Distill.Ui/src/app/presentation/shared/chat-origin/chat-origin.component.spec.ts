// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ChatContext } from '../../../domain/models/shared/chat-context.type';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ChatOriginComponent } from './chat-origin.component';

describe('ChatOriginComponent', () => {
  let fixture: ComponentFixture<ChatOriginComponent>;
  let host: HTMLElement;

  const show = async (chatContext: ChatContext | null, label: string): Promise<void> => {
    TestBed.configureTestingModule({ imports: [ChatOriginComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(ChatOriginComponent);
    fixture.componentRef.setInput('chatContext', chatContext);
    fixture.componentRef.setInput('label', label);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  it.each([
    ['DirectMessage', 'Anna Muster', 'Direct message: Anna Muster'],
    ['GroupMessage', 'Gruppennachricht', 'Group message: Gruppennachricht'],
    ['ThreadReply', '#general (Thread)', 'Thread reply: #general (Thread)'],
    ['Mention', '#general', 'Mention: #general'],
  ] as const)('says the kind %s and the label', async (chatContext, label, expected) => {
    await show(chatContext, label);

    expect(textOf(host)).toBe(expected);
  });

  it('says "a conversation" when the label is empty', async () => {
    await show('DirectMessage', '');

    expect(textOf(host)).toBe('Direct message: a conversation');
  });

  it('shows the label alone without a kind, or for a kind it does not know', async () => {
    await show(null, '#general');
    expect(textOf(host)).toBe('#general');

    fixture.componentRef.setInput('chatContext', 'Broadcast' as ChatContext);
    await settle(fixture);
    expect(textOf(host)).toBe('#general');

    fixture.componentRef.setInput('chatContext', 'toString' as ChatContext);
    await settle(fixture);
    expect(textOf(host)).toBe('#general');
  });

  it('shows a label that looks like markup as text', async () => {
    await show('Mention', '<img src=x onerror=alert(1)>');

    expect(textOf(host)).toBe('Mention: <img src=x onerror=alert(1)>');
    expect(host.querySelector('img')).toBeNull();
  });
});
