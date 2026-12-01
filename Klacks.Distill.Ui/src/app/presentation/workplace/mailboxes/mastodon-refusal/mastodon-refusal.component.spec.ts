// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MastodonRefusal } from '../../../../application/mastodon/mastodon-refusal.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { MastodonRefusalComponent } from './mastodon-refusal.component';

describe('MastodonRefusalComponent', () => {
  let fixture: ComponentFixture<MastodonRefusalComponent>;
  let host: HTMLElement;

  const show = async (refusal: Partial<MastodonRefusal> & Pick<MastodonRefusal, 'key'>): Promise<void> => {
    TestBed.configureTestingModule({ imports: [MastodonRefusalComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(MastodonRefusalComponent);
    fixture.componentRef.setInput('refusal', { missingScopes: [], writableScopes: [], retryAfterSeconds: null, ...refusal });
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  it('says how long to wait, in words of the UI language', async () => {
    await show({ key: 'mastodon-token.error.rate-limited-wait', retryAfterSeconds: 90 });

    expect(textOf(host)).toBe('Your Mastodon instance is slowing down requests right now. Try again in 1 minute 30 seconds.');
  });

  it('says "later" when the instance named no wait', async () => {
    await show({ key: 'mastodon-token.error.rate-limited' });

    expect(textOf(host)).toBe('Your Mastodon instance is slowing down requests right now. Try again later.');
  });

  it('names the missing rights by name', async () => {
    await show({ key: 'mastodon-token.error.scopes-missing', missingScopes: ['profile', 'read:notifications'] });

    expect(textOf(host)).toContain('The key is missing these rights: profile, read:notifications.');
  });

  it('says that the key may write, naming the rights, and what to do', async () => {
    await show({ key: 'mastodon-token.error.scopes-writable', writableScopes: ['write:statuses', 'follow'] });

    expect(textOf(host)).toContain('may write: write:statuses, follow');
    expect(textOf(host)).toContain('create a new one with only reading rights');
  });

  it('names both lists in one sentence', async () => {
    await show({ key: 'mastodon-token.error.scopes-both', missingScopes: ['profile'], writableScopes: ['other'] });

    expect(textOf(host)).toContain('profile');
    expect(textOf(host)).toContain('other');
  });

  it('shows every part as plain text', async () => {
    await show({ key: 'mastodon-token.error.scopes-missing', missingScopes: ['<b>x</b>'] });

    expect(textOf(host)).toContain('<b>x</b>');
    expect(host.querySelector('b')).toBeNull();
  });

  it('shows the sentence of any other status without parameters', async () => {
    await show({ key: 'mastodon-token.error.refused' });

    expect(textOf(host)).toBe('Your Mastodon instance does not accept this key. Check that it is the access token of your application and copy it again.');
  });
});
