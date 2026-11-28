// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { BotMessagesSwitchComponent } from './bot-messages-switch.component';

const HINT =
  'Applies to direct messages and group messages from apps, to mentions of you and to replies in threads you write in or are mentioned in. What a bot only writes in a channel without mentioning you, Distill does not read.';
const TIMING =
  'Switching off takes effect at once. Switching on takes effect from the next pass; what bots wrote in the meantime, Distill does not fetch later.';

describe('BotMessagesSwitchComponent', () => {
  let fixture: ComponentFixture<BotMessagesSwitchComponent>;
  let host: HTMLElement;

  const show = async (inputs: Record<string, unknown> = {}): Promise<void> => {
    TestBed.configureTestingModule({ imports: [BotMessagesSwitchComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(BotMessagesSwitchComponent);
    const all: Record<string, unknown> = { idPrefix: 'test', includeBotMessages: true, ...inputs };
    for (const [name, value] of Object.entries(all)) fixture.componentRef.setInput(name, value);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const input = (): HTMLInputElement => host.querySelector('#test-bot-messages') as HTMLInputElement;

  it('is a switch with a bound label and its hint, and no timing note unless asked for', async () => {
    await show();

    expect(input().type).toBe('checkbox');
    expect(input().getAttribute('role')).toBe('switch');
    expect(input().checked).toBe(true);
    expect(input().disabled).toBe(false);
    expect(textOf(host.querySelector('label[for="test-bot-messages"]'))).toBe('Also read messages from bots and apps');
    expect(textOf(host.querySelector('#test-bot-messages-hint'))).toBe(HINT);
    expect(input().getAttribute('aria-describedby')).toBe('test-bot-messages-hint');
    expect(host.querySelector('#test-bot-messages-timing')).toBeNull();
  });

  it('adds the timing note and connects it to the switch when asked for', async () => {
    await show({ timingNote: true });

    expect(textOf(host.querySelector('#test-bot-messages-timing'))).toBe(TIMING);
    expect(input().getAttribute('aria-describedby')).toBe('test-bot-messages-hint test-bot-messages-timing');
  });

  it('says the hint and the timing it is given', async () => {
    await show({
      timingNote: true,
      hintKey: 'processing-mode.bot-messages-hint-telegram',
      timingKey: 'processing-mode.bot-messages-timing-telegram',
    });

    expect(textOf(host.querySelector('#test-bot-messages-hint'))).toContain('private chats with bots');
    expect(textOf(host.querySelector('#test-bot-messages-timing'))).toContain('Switching off takes effect from the next pass at the latest.');
  });

  it('shows the value it is given and hands a change back', async () => {
    await show({ includeBotMessages: false });
    expect(input().checked).toBe(false);

    input().click();
    await settle(fixture);

    expect(fixture.componentInstance.includeBotMessages()).toBe(true);
  });

  it('is disabled while the dialog saves', async () => {
    await show({ disabled: true });

    expect(input().disabled).toBe(true);
  });
});
