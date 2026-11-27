// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SlackRefusal } from '../../../../application/slack/slack-refusal.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SlackRefusalComponent } from './slack-refusal.component';

describe('SlackRefusalComponent', () => {
  let fixture: ComponentFixture<SlackRefusalComponent>;
  let host: HTMLElement;

  const show = async (refusal: SlackRefusal): Promise<void> => {
    TestBed.configureTestingModule({ imports: [SlackRefusalComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(SlackRefusalComponent);
    fixture.componentRef.setInput('refusal', refusal);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  it('says how long to wait, in words of the UI language', async () => {
    await show({ key: 'slack-token.error.rate-limited-wait', missingScopes: [], retryAfterSeconds: 90 });

    expect(textOf(host)).toBe('Slack is slowing down requests right now. Try again in 1 minute 30 seconds.');
  });

  it('says "later" when Slack named no wait', async () => {
    await show({ key: 'slack-token.error.rate-limited', missingScopes: [], retryAfterSeconds: null });

    expect(textOf(host)).toBe('Slack is slowing down requests right now. Try again later.');
  });

  it('names the missing permissions by name', async () => {
    await show({ key: 'slack-token.error.missing-scopes', missingScopes: ['im:history', 'search:read'], retryAfterSeconds: null });

    expect(textOf(host)).toContain('The app is missing these permissions: im:history, search:read.');
  });

  it('shows every part as plain text', async () => {
    await show({ key: 'slack-token.error.missing-scopes', missingScopes: ['<b>x</b>'], retryAfterSeconds: null });

    expect(textOf(host)).toContain('<b>x</b>');
    expect(host.querySelector('b')).toBeNull();
  });

  it('shows the sentence of any other status without parameters', async () => {
    await show({ key: 'slack-token.error.refused', missingScopes: [], retryAfterSeconds: null });

    expect(textOf(host)).toBe('Slack does not accept this key. Check that the app is installed and copy the key again.');
  });
});
