// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProcessingModeChoiceComponent } from './processing-mode-choice.component';

describe('ProcessingModeChoiceComponent', () => {
  let fixture: ComponentFixture<ProcessingModeChoiceComponent>;
  let host: HTMLElement;

  const show = async (inputs: Record<string, unknown> = {}): Promise<void> => {
    TestBed.configureTestingModule({ imports: [ProcessingModeChoiceComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(ProcessingModeChoiceComponent);
    const all: Record<string, unknown> = { idPrefix: 'test', mode: 'Distill', previewEnabled: true, ...inputs };
    for (const [name, value] of Object.entries(all)) fixture.componentRef.setInput(name, value);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const input = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;

  it('offers both modes with one honest sentence each and the preview switch with what it does', async () => {
    await show();

    expect(textOf(host.querySelector('legend'))).toBe('What Distill does with the messages');
    expect(textOf(host.querySelector('label[for="test-distill"]'))).toBe('Summarise with AI');
    const distillHint = textOf(host.querySelector('#test-distill-hint'));
    expect(distillHint).toContain('The AI provider you chose in the settings, section "AI", gets the text of each message');
    expect(distillHint).toContain('up to three earlier messages of the same conversation with the display names of their senders');
    expect(distillHint).toContain('the display name of the sender, the time the message arrived and the kind of conversation');
    expect(distillHint).toContain('for thread replies and mentions also the name of the conversation, such as the channel');
    expect(distillHint).toContain("but never Slack's technical ids.");
    expect(distillHint).not.toContain('(channel or group)');
    expect(distillHint.split('. ').length).toBeLessThanOrEqual(2);
    expect(distillHint).toContain(
      'Distill does not store the text of the message; it stores the summary the AI writes, which can quote from the message, and, for a note written without AI, the preview described below.',
    );
    expect(textOf(host.querySelector('label[for="test-notify-only"]'))).toBe('Only notify');
    expect(textOf(host.querySelector('#test-notify-only-hint'))).toContain('Nothing goes to an AI provider.');
    expect(textOf(host.querySelector('#test-notify-only-hint'))).toContain('at most 280 characters from the start of the message');
    expect(textOf(host.querySelector('label[for="test-preview"]'))).toBe('Store a preview');
    expect(textOf(host.querySelector('#test-preview-hint'))).toContain('shows at most 280 characters from the start of the message, and this text is then stored in Distill');
    expect(textOf(host)).not.toContain('first 280');
    expect(textOf(host.querySelector('#test-preview-hint'))).toContain('delivered again after a switch');
    expect(textOf(host)).not.toContain('next pass');
    expect(input('test-distill').checked).toBe(true);
    expect(input('test-notify-only').checked).toBe(false);
    expect(input('test-preview').checked).toBe(true);
    expect(input('test-preview').getAttribute('role')).toBe('switch');
    expect(input('test-distill').getAttribute('aria-describedby')).toBe('test-distill-hint');
    expect(input('test-notify-only').getAttribute('aria-describedby')).toBe('test-notify-only-hint');
    expect(input('test-preview').getAttribute('aria-describedby')).toBe('test-preview-hint');
  });

  it('changes the mode and the preview switch', async () => {
    await show();

    input('test-notify-only').click();
    input('test-preview').click();
    await settle(fixture);

    expect(fixture.componentInstance.mode()).toBe('NotifyOnly');
    expect(fixture.componentInstance.previewEnabled()).toBe(false);
  });

  it('shows the preview switch also in "only notify"', async () => {
    await show({ mode: 'NotifyOnly', previewEnabled: false });

    expect(input('test-notify-only').checked).toBe(true);
    expect(input('test-preview').checked).toBe(false);
    expect(input('test-preview').disabled).toBe(false);
  });

  it('offers no mode at all when this kind of account may never use AI, says why, and leaves the preview switch free', async () => {
    await show({ aiAllowed: false, mode: 'NotifyOnly' });

    expect(host.querySelector('fieldset')).toBeNull();
    expect(host.querySelector('#test-distill')).toBeNull();
    expect(host.querySelector('#test-notify-only')).toBeNull();
    expect(textOf(host.querySelector('#test-no-ai'))).toBe('Distill allows no AI for this kind of account. It stays on "Only notify".');
    expect(input('test-preview').disabled).toBe(false);
  });

  it('says the reason and the preview hint it is given', async () => {
    await show({
      aiAllowed: false,
      mode: 'NotifyOnly',
      noAiReasonKey: 'processing-mode.ai-not-allowed',
      previewHintKey: 'processing-mode.preview-hint-telegram',
    });

    expect(textOf(host.querySelector('#test-no-ai'))).toContain('Distill allows no AI for this kind of account');
    expect(textOf(host.querySelector('#test-preview-hint'))).toContain('a Telegram note that Distill writes without AI shows at most 280 characters');
    expect(input('test-preview').getAttribute('aria-describedby')).toBe('test-preview-hint');
  });

  it('disables everything while the dialog saves', async () => {
    await show({ disabled: true });

    expect((host.querySelector('fieldset') as HTMLFieldSetElement).disabled).toBe(true);
    expect(input('test-preview').disabled).toBe(true);
  });
});
