// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { LinkedDevicesPageService } from '../../../../application/linked-devices/linked-devices-page.service';
import { settle, textOf } from '../../../../testing/dom.testing';
import { answerLinkedDeviceReads, helperOf } from '../../../../testing/linked-devices.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { AccountKindDialogComponent } from './account-kind-dialog.component';

describe('AccountKindDialogComponent', () => {
  let fixture: ComponentFixture<AccountKindDialogComponent>;
  let host: HTMLElement;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let http: HttpTestingController;

  beforeEach(async () => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [AccountKindDialogComponent],
      providers: [
        { provide: NgbActiveModal, useValue: activeModal },
        LinkedDevicesPageService,
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountKindDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  afterEach(() => {
    answerLinkedDeviceReads(http);
    http.verify();
  });

  const click = (id: string): void => (host.querySelector(`#${id}`) as HTMLButtonElement).click();

  it('asks what to add, with a mailbox and Slack, each with one plain sentence', () => {
    expect(textOf(host.querySelector('#account-kind-title'))).toBe('What would you like to add?');
    expect(textOf(host.querySelector('#account-kind-mail'))).toBe('Mailbox (e-mail)');
    expect(textOf(host.querySelector('#account-kind-mail-hint'))).toContain('with a password or with the sign-in at Microsoft');
    expect(textOf(host.querySelector('#account-kind-slack'))).toBe('Slack');
    expect(textOf(host.querySelector('#account-kind-slack-hint'))).toContain(
      'direct messages, group messages, replies in threads you write in or are mentioned in, and mentions',
    );
    expect(textOf(host.querySelector('#account-kind-slack-hint'))).toContain('up to three earlier messages of the conversation as context');
    expect(host.querySelector('#account-kind-mail')?.getAttribute('aria-describedby')).toBe('account-kind-mail-hint');
    expect(host.querySelector('#account-kind-slack')?.getAttribute('aria-describedby')).toBe('account-kind-slack-hint');
  });

  it('offers Telegram with one plain sentence that says it runs without AI until the user switches it on', () => {
    expect(textOf(host.querySelector('#account-kind-telegram'))).toBe('Telegram');
    expect(textOf(host.querySelector('#account-kind-telegram-hint'))).toContain('Without AI until you switch it on yourself in the mode settings of the account');
    expect(textOf(host.querySelector('#account-kind-telegram-hint'))).not.toContain('for now');
    expect(host.querySelector('#account-kind-telegram')?.getAttribute('aria-describedby')).toBe('account-kind-telegram-hint');
  });

  it('offers Mastodon with one plain sentence about what it reads and what is ignored', () => {
    expect(textOf(host.querySelector('#account-kind-mastodon'))).toBe('Mastodon');
    expect(textOf(host.querySelector('#account-kind-mastodon-hint'))).toContain('mentions, replies and direct messages');
    expect(textOf(host.querySelector('#account-kind-mastodon-hint'))).toContain('Likes, boosts and new followers are ignored');
    expect(host.querySelector('#account-kind-mastodon')?.getAttribute('aria-describedby')).toBe('account-kind-mastodon-hint');
  });

  it('offers Hacker News with one plain sentence about what it reads and what is ignored', () => {
    expect(textOf(host.querySelector('#account-kind-hacker-news'))).toBe('Hacker News');
    expect(textOf(host.querySelector('#account-kind-hacker-news-hint'))).toContain('Direct replies to your own comments and stories');
    expect(textOf(host.querySelector('#account-kind-hacker-news-hint'))).toContain('Votes and everything else are ignored');
    expect(host.querySelector('#account-kind-hacker-news')?.getAttribute('aria-describedby')).toBe('account-kind-hacker-news-hint');
  });

  it('offers a Discourse forum with one plain sentence that names what is read and what is ignored', () => {
    expect(textOf(host.querySelector('#account-kind-discourse'))).toBe('Discourse forum');
    expect(textOf(host.querySelector('#account-kind-discourse-hint'))).toContain('Mentions, replies, quotes and private messages from a forum of your choice');
    expect(textOf(host.querySelector('#account-kind-discourse-hint'))).toContain('Likes and everything else are ignored');
    expect(host.querySelector('#account-kind-discourse')?.getAttribute('aria-describedby')).toBe('account-kind-discourse-hint');
  });

  it('closes with "discourse" for a Discourse forum', () => {
    click('account-kind-discourse');

    expect(activeModal.close).toHaveBeenCalledWith('discourse');
  });

  it('offers a Misskey server with one plain sentence that names what is read and what is ignored', () => {
    expect(textOf(host.querySelector('#account-kind-misskey'))).toBe('Misskey');
    expect(textOf(host.querySelector('#account-kind-misskey-hint'))).toContain('Mentions, replies, quotes, direct notes and chat messages from a Misskey server of your choice');
    expect(textOf(host.querySelector('#account-kind-misskey-hint'))).toContain('Reactions and everything else are ignored');
    expect(host.querySelector('#account-kind-misskey')?.getAttribute('aria-describedby')).toBe('account-kind-misskey-hint');
  });

  it('closes with "misskey" for a Misskey server', () => {
    click('account-kind-misskey');

    expect(activeModal.close).toHaveBeenCalledWith('misskey');
  });

  it('closes with "hacker-news" for Hacker News', () => {
    click('account-kind-hacker-news');

    expect(activeModal.close).toHaveBeenCalledWith('hacker-news');
  });

  it('closes with "mastodon" for Mastodon', () => {
    click('account-kind-mastodon');

    expect(activeModal.close).toHaveBeenCalledWith('mastodon');
  });

  it('closes with "telegram" for Telegram', () => {
    click('account-kind-telegram');

    expect(activeModal.close).toHaveBeenCalledWith('telegram');
  });

  it('puts the dialog focus on the first choice', () => {
    expect(host.querySelector('#account-kind-mail')?.hasAttribute('ngbautofocus')).toBe(true);
  });

  it('closes with "mail" for a mailbox', () => {
    click('account-kind-mail');

    expect(activeModal.close).toHaveBeenCalledWith('mail');
  });

  it('closes with "slack" for Slack', () => {
    click('account-kind-slack');

    expect(activeModal.close).toHaveBeenCalledWith('slack');
  });

  it('is dismissed on cancel', () => {
    click('account-kind-cancel');

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  describe('WhatsApp and Signal', () => {
    const button = (id: string): HTMLButtonElement => host.querySelector(`#${id}`) as HTMLButtonElement;

    it('offers both disabled with "checking" while the helper list loads, and enables a usable one once it answered', async () => {
      expect(button('account-kind-whatsapp').disabled).toBe(true);
      expect(textOf(host.querySelector('#account-kind-whatsapp-state'))).toContain('Distill is checking the helper program');

      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'FileMissing' })]);
      await settle(fixture);

      expect(button('account-kind-whatsapp').disabled).toBe(false);
      expect(textOf(host.querySelector('#account-kind-whatsapp-state'))).toBe('');
      expect(button('account-kind-signal').disabled).toBe(true);
      expect(textOf(host.querySelector('#account-kind-signal-state'))).toBe('The Signal helper program is missing in this installation. It is part of Distill and comes with the next update.');
      expect(button('account-kind-signal').getAttribute('aria-describedby')).toBe('account-kind-signal-hint account-kind-signal-state');
      expect(textOf(host.querySelector('#account-kind-whatsapp-hint'))).toContain('Always without AI');
    });

    it('closes with "whatsapp" or "signal" only for a usable helper', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal')]);
      await settle(fixture);

      click('account-kind-whatsapp');
      expect(activeModal.close).toHaveBeenCalledWith('whatsapp');
      click('account-kind-signal');
      expect(activeModal.close).toHaveBeenCalledWith('signal');
    });

    it('never closes with a network whose helper is refused, and names the reason', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp', { available: false, reason: 'HashMismatch' }), helperOf('Signal', { available: false, reason: 'UnsupportedContract' })]);
      await settle(fixture);

      fixture.componentInstance.chooseWhatsApp();
      fixture.componentInstance.chooseSignal();

      expect(activeModal.close).not.toHaveBeenCalled();
      expect(textOf(host.querySelector('#account-kind-whatsapp-state'))).toContain('checksum of the helper program does not match');
      expect(textOf(host.querySelector('#account-kind-signal-state'))).toContain('does not match this version of Distill');
    });

    it('says the check failed when the helper list could not be read', async () => {
      http.expectOne({ method: 'GET', url: '/api/linked-device-helpers' }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(button('account-kind-whatsapp').disabled).toBe(true);
      expect(textOf(host.querySelector('#account-kind-whatsapp-state'))).toContain('could not check whether the helper program is ready');
    });

    it('checks again from the icon next to an unusable helper, and offers no icon for a usable one', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'FileMissing' })]);
      await settle(fixture);

      expect(host.querySelector('#account-kind-whatsapp-check')).toBeNull();
      const check = button('account-kind-signal-check');
      expect(check.getAttribute('aria-label')).toBe('Check again');

      check.click();
      await settle(fixture);

      expect(textOf(host.querySelector('#account-kind-signal-state'))).toContain('Distill is checking the helper program');
      expect(button('account-kind-signal-check').disabled).toBe(true);
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal')]);
      await settle(fixture);

      expect(button('account-kind-signal').disabled).toBe(false);
      expect(host.querySelector('#account-kind-signal-check')).toBeNull();
    });

    it('offers to install the Signal helper only when the server can, installs it and makes Signal selectable', async () => {
      answerLinkedDeviceReads(http, [
        helperOf('WhatsApp', { available: false, reason: 'NotConfigured' }),
        helperOf('Signal', { available: false, reason: 'FileMissing', installable: true }),
      ]);
      await settle(fixture);

      expect(host.querySelector('#account-kind-whatsapp-install')).toBeNull();
      const install = button('account-kind-signal-install');
      expect(install.getAttribute('aria-label')).toBe('Install helper program');

      install.click();
      await settle(fixture);
      const request = http.expectOne({ method: 'POST', url: '/api/linked-device-helpers/signal/install' });
      expect(textOf(host.querySelector('#account-kind-signal-installing'))).toContain('being downloaded and checked');

      request.flush({ outcome: 'Installed' });
      await settle(fixture);
      answerLinkedDeviceReads(http, [helperOf('WhatsApp', { available: false, reason: 'NotConfigured' }), helperOf('Signal')]);
      await settle(fixture);

      expect(button('account-kind-signal').disabled).toBe(false);
      expect(host.querySelector('#account-kind-signal-install')).toBeNull();
      expect(textOf(host.querySelector('#account-kind-signal-install-result'))).toBe('The helper program is installed and checked. Signal is ready now.');
    });

    it('keeps a usable Signal helper selectable when a newer one is published and offers the new version', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal', { updateAvailable: true })]);
      await settle(fixture);

      expect(button('account-kind-signal').disabled).toBe(false);
      expect(textOf(host.querySelector('#account-kind-signal-state'))).toBe('A new version of the helper program is published.');
      expect(button('account-kind-signal-install').getAttribute('aria-label')).toBe('Install new version');
    });

    it('says plainly when the install was refused and leaves Signal disabled', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'FileMissing', installable: true })]);
      await settle(fixture);

      button('account-kind-signal-install').click();
      http.expectOne({ method: 'POST', url: '/api/linked-device-helpers/signal/install' }).flush({ outcome: 'CheckFailed' });
      await settle(fixture);

      expect(button('account-kind-signal').disabled).toBe(true);
      expect(textOf(host.querySelector('#account-kind-signal-install-result'))).toContain('The check failed');
    });

    it('keeps an old but usable helper selectable and shows the age warning', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp', { ageWarning: true, ageDays: 70 }), helperOf('Signal')]);
      await settle(fixture);

      expect(button('account-kind-whatsapp').disabled).toBe(false);
      expect(textOf(host.querySelector('#account-kind-whatsapp-state'))).toBe(
        'This helper program is 70 days old. WhatsApp stops accepting old versions at some point; the next Distill update brings the new one.',
      );
      expect(host.querySelector('#account-kind-whatsapp-state')?.classList).toContain('choice-state-warning');
      expect(textOf(host.querySelector('#account-kind-signal-state'))).toBe('');
    });

    it('names only why an old helper cannot be used, and keeps the last reason and the check icon after a failed check', async () => {
      answerLinkedDeviceReads(http, [helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'NoHello', ageWarning: true, ageDays: 80 })]);
      await settle(fixture);

      expect(textOf(host.querySelector('#account-kind-signal-state'))).toContain('did not answer when it started');
      expect(textOf(host.querySelector('#account-kind-signal-state'))).not.toContain('80 days');

      button('account-kind-signal-check').click();
      http.expectOne({ method: 'GET', url: '/api/linked-device-helpers' }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(host.querySelector('#account-kind-signal-state'))).toContain('did not answer when it started');
      expect(button('account-kind-signal-check').disabled).toBe(false);
    });
  });
});
