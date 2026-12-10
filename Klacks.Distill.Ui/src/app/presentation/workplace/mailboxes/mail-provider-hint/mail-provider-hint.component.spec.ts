// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { mailProviderHint } from '../../../../domain/helpers/mail-provider-hint.helper';
import { MailProviderHint } from '../../../../domain/models/mailboxes/mail-provider-hint.interface';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { MailProviderHintComponent } from './mail-provider-hint.component';

describe('MailProviderHintComponent', () => {
  const render = (hint: MailProviderHint): HTMLElement => {
    TestBed.configureTestingModule({ imports: [MailProviderHintComponent], providers: [englishTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(MailProviderHintComponent);
    fixture.componentRef.setInput('hint', hint);
    fixture.componentRef.setInput('hintId', 'test-hint');
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('shows the sentence of the provider under the given id', () => {
    const host = render(mailProviderHint('imap.gmail.com') as MailProviderHint);

    expect(host.querySelector('#test-hint')).not.toBeNull();
    expect(textOf(host.querySelector('.provider-hint-text'))).toContain('Google app password');
  });

  it('opens every help page in a new tab without access to Distill', () => {
    const host = render(mailProviderHint('imap.gmail.com') as MailProviderHint);
    const links = Array.from(host.querySelectorAll<HTMLAnchorElement>('a'));

    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      'https://support.google.com/accounts/answer/185833',
      'https://myaccount.google.com/apppasswords',
    ]);
    expect(links.every((link) => link.target === '_blank' && link.rel === 'noopener noreferrer')).toBe(true);
    expect(links.every((link) => textOf(link) !== '')).toBe(true);
  });

  it('shows no list when the hint has no link', () => {
    const host = render({ textKey: 'mail-provider.hint.hostpoint', links: [] });

    expect(host.querySelector('ul')).toBeNull();
  });
});
