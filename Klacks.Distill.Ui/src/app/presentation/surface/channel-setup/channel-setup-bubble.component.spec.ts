// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { SignalHelperInstallService } from '../../../application/linked-devices/signal-helper-install.service';
import { SetupPlaybookRunService } from '../../../application/setup-playbook/setup-playbook-run.service';
import { ChannelGuideProgress } from '../../../domain/models/channel-setup/channel-guide-progress.interface';
import { ChannelGuideView } from '../../../domain/models/channel-setup/channel-guide-view.type';
import { ChannelSetupEntry } from '../../../domain/models/channel-setup/channel-setup-entry.interface';
import { ChannelSetupOverview } from '../../../domain/models/channel-setup/channel-setup-overview.interface';
import { ChannelUnavailableReason } from '../../../domain/models/channel-setup/channel-unavailable-reason.type';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { SetupPlaybookRun } from '../../../domain/models/setup-playbook/setup-playbook-run.interface';
import { channelSetupEntryOf, channelSetupOverviewOf } from '../../../testing/channel-setup.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { setupPlaybookRunOf } from '../../../testing/setup-playbook.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ChannelSetupBubbleComponent } from './channel-setup-bubble.component';

const TELEGRAM = channelSetupEntryOf({
  kind: 'Telegram',
  nameKey: 'account-kind.telegram',
  needKey: 'channel-setup.need.telegram',
  helpKey: 'channel-setup.help.telegram',
});

describe('ChannelSetupBubbleComponent', () => {
  let fixture: ComponentFixture<ChannelSetupBubbleComponent>;
  let host: HTMLElement;
  let overview: WritableSignal<ChannelSetupOverview | null>;
  let view: WritableSignal<ChannelGuideView>;
  let current: WritableSignal<SourceKind | null>;
  let progress: WritableSignal<ChannelGuideProgress>;
  let busy: WritableSignal<boolean>;
  let errorKey: WritableSignal<string | null>;
  let unconnected: WritableSignal<readonly ChannelSetupEntry[]>;
  let picked: WritableSignal<ReadonlySet<SourceKind>>;
  let guide: Record<'choose' | 'postpone' | 'reopenCurrent' | 'skipCurrent' | 'close' | 'loadOverview' | 'togglePick', ReturnType<typeof vi.fn>>;
  let installing: WritableSignal<boolean>;
  let resultKey: WritableSignal<string | null>;
  let succeeded: WritableSignal<boolean>;
  let install: ReturnType<typeof vi.fn>;
  let installs: WritableSignal<number>;
  let reset: ReturnType<typeof vi.fn>;
  let playbookRun: WritableSignal<SetupPlaybookRun | null>;

  const render = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ChannelSetupBubbleComponent],
      providers: [
        englishTranslation(),
        { provide: ChannelSetupGuideService, useValue: { overview, view, current, progress, busy, errorKey, unconnected, picked, ...guide } },
        { provide: SignalHelperInstallService, useValue: { installing, resultKey, succeeded, installs, install, reset } },
        { provide: SetupPlaybookRunService, useValue: { run: playbookRun, pick: vi.fn(), aiReady: signal(true) } },
      ],
    });
    useEnglish();
    fixture = TestBed.createComponent(ChannelSetupBubbleComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const items = (): HTMLElement[] => Array.from(host.querySelectorAll('li'));
  const checkbox = (item: HTMLElement): HTMLInputElement => item.querySelector('input[type="checkbox"]') as HTMLInputElement;
  const button = (selector: string): HTMLButtonElement => host.querySelector(selector) as HTMLButtonElement;

  beforeEach(() => {
    overview = signal<ChannelSetupOverview | null>(null);
    view = signal<ChannelGuideView>('closed');
    current = signal<SourceKind | null>(null);
    progress = signal<ChannelGuideProgress>({ index: 1, total: 0 });
    busy = signal(false);
    errorKey = signal<string | null>(null);
    unconnected = signal<readonly ChannelSetupEntry[]>([]);
    picked = signal<ReadonlySet<SourceKind>>(new Set<SourceKind>());
    guide = {
      choose: vi.fn(),
      postpone: vi.fn(),
      reopenCurrent: vi.fn(),
      skipCurrent: vi.fn(),
      close: vi.fn(),
      loadOverview: vi.fn(),
      togglePick: vi.fn((kind: SourceKind) =>
        picked.update((kinds) => (kinds.has(kind) ? new Set([...kinds].filter((each) => each !== kind)) : new Set([...kinds, kind]))),
      ),
    };
    installing = signal(false);
    resultKey = signal<string | null>(null);
    succeeded = signal(false);
    installs = signal(0);
    install = vi.fn(() => installs.update((count) => count + 1));
    reset = vi.fn();
    playbookRun = signal<SetupPlaybookRun | null>(null);
  });

  afterEach(() => TestBed.resetTestingModule());

  it('is a status region that is there before the guide opens and shows nothing while it is closed', async () => {
    await render();

    expect(host.querySelector('[role="status"]')).not.toBeNull();
    expect(host.querySelector('.channel-bubble')).toBeNull();
  });

  it('the selection lists every kind the server sent, marks connected ones and disables unavailable ones with their reason', async () => {
    overview.set(
      channelSetupOverviewOf({
        channels: [
          channelSetupEntryOf({ accounts: 1 }),
          channelSetupEntryOf({
            kind: 'WhatsApp',
            nameKey: 'account-kind.whatsapp',
            needKey: 'channel-setup.need.whatsapp',
            helpKey: 'channel-setup.help.whatsapp',
            available: false,
            reason: 'HelperMissing',
          }),
          TELEGRAM,
        ],
      }),
    );
    view.set('selection');
    await render();

    expect(items().map((item) => textOf(item.querySelector('label')))).toEqual(['Mailbox (e-mail)', 'WhatsApp', 'Telegram']);
    expect(textOf(items()[0].querySelector('.channel-connected'))).toBe('connected');
    expect(items()[2].querySelector('.channel-connected')).toBeNull();
    expect(checkbox(items()[0]).disabled).toBe(false);
    expect(checkbox(items()[1]).disabled).toBe(true);
    expect(textOf(items()[1].querySelector('.channel-reason'))).toBe('Not available here: the helper program is not installed.');
    expect(textOf(items()[2].querySelector('.channel-need'))).toBe('Your Telegram account, api_id and api_hash, your phone for the code.');
  });

  it('offers to install the Signal helper where the server can, and reads the guide again after a success', async () => {
    const signalEntry = channelSetupEntryOf({
      kind: 'Signal',
      nameKey: 'account-kind.signal',
      needKey: 'channel-setup.need.signal',
      helpKey: 'channel-setup.help.signal',
      available: false,
      reason: 'HelperMissing',
      installable: true,
    });
    const whatsApp = channelSetupEntryOf({ kind: 'WhatsApp', nameKey: 'account-kind.whatsapp', available: false, reason: 'HelperMissing' });
    overview.set(channelSetupOverviewOf({ channels: [whatsApp, signalEntry] }));
    view.set('selection');
    await render();

    expect(items()[0].querySelector('.channel-install-button')).toBeNull();
    const installButton = items()[1].querySelector('.channel-install-button') as HTMLButtonElement;
    expect(textOf(installButton)).toBe('Install helper program');

    installButton.click();
    await settle(fixture);

    expect(install).toHaveBeenCalledTimes(1);
    expect(guide.loadOverview).toHaveBeenCalledTimes(1);
  });

  it('shows progress and a refused install in plain words', async () => {
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf({ kind: 'Signal', available: false, reason: 'HelperMissing', installable: true })] }));
    view.set('selection');
    installing.set(true);
    await render();

    expect(button('.channel-install-button').disabled).toBe(true);
    expect(textOf(host.querySelector('.channel-install-state'))).toContain('being downloaded and checked');

    installing.set(false);
    resultKey.set('linked-device.signal-helper.outcome.not-published');
    await settle(fixture);

    expect(textOf(host.querySelector('.channel-install-failed'))).toBe('The helper program is not published yet. Nothing was installed; try again later.');
  });

  it('keeps the success message under Signal after the guide was read again, and forgets it when the guide closes', async () => {
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf({ kind: 'Signal', nameKey: 'account-kind.signal' })] }));
    view.set('selection');
    resultKey.set('linked-device.signal-helper.outcome.installed');
    succeeded.set(true);
    await render();

    expect(host.querySelector('.channel-install-button')).toBeNull();
    expect(textOf(host.querySelector('.channel-install-state'))).toBe('The helper program is installed and checked. Signal is ready now.');
    expect(reset).not.toHaveBeenCalled();

    view.set('closed');
    await settle(fixture);

    expect(reset).toHaveBeenCalledTimes(1);
  });

  it('a reason the client does not know shows the fallback text instead of failing', async () => {
    const unknownReason = 'HelperVanished' as unknown as ChannelUnavailableReason;
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf({ available: false, reason: unknownReason })] }));
    view.set('selection');
    await render();

    expect(textOf(items()[0].querySelector('.channel-reason'))).toBe('The text for this channel is missing.');
  });

  it('shows the limitation of a kind under it', async () => {
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf({ limitKey: 'channel-setup.limit.microsoft-missing' })] }));
    view.set('selection');
    await render();

    expect(textOf(items()[0].querySelector('.channel-limit'))).toContain('The Microsoft sign-in is switched off on this installation');
  });

  it('the mail route names the services from the server', async () => {
    overview.set(channelSetupOverviewOf({ mailRouteServices: ['Instagram', 'Teams'] }));
    view.set('selection');
    await render();

    expect(textOf(host.querySelector('.channel-mail-route'))).toContain('Instagram, Teams are not channels of their own');
  });

  it('"Los" sends the picked kinds in server order and is disabled while none is picked', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('selection');
    await render();
    expect(button('button.channel-go').disabled).toBe(true);

    checkbox(items()[1]).click();
    checkbox(items()[0]).click();
    await settle(fixture);
    expect(button('button.channel-go').disabled).toBe(false);
    button('button.channel-go').click();

    expect(guide['choose']).toHaveBeenCalledWith(['Imap', 'Telegram']);
  });

  it('a tick is taken while the guide reads its state, and only "Los" waits for it', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('selection');
    busy.set(true);
    await render();

    expect(checkbox(items()[1]).disabled).toBe(false);
    checkbox(items()[1]).click();
    await settle(fixture);

    expect(checkbox(items()[1]).checked).toBe(true);
    expect(button('button.channel-go').disabled).toBe(true);
    busy.set(false);
    await settle(fixture);
    expect(button('button.channel-go').disabled).toBe(false);
  });

  it('a click on the line "what you need" ticks the kind like a click on its name', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('selection');
    await render();

    (items()[1].querySelector('label.channel-need') as HTMLLabelElement).click();
    await settle(fixture);

    expect(checkbox(items()[1]).checked).toBe(true);
    expect(guide['togglePick']).toHaveBeenCalledWith('Telegram');
  });

  it('shows the ticks the guide holds, so a bubble built again keeps them', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('selection');
    picked.set(new Set<SourceKind>(['Telegram']));
    await render();

    expect(checkbox(items()[0]).checked).toBe(false);
    expect(checkbox(items()[1]).checked).toBe(true);
  });

  it('"Los" leaves out a ticked kind that is no longer available', async () => {
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf(), { ...TELEGRAM, available: false, reason: 'HelperMissing' }] }));
    view.set('selection');
    picked.set(new Set<SourceKind>(['Imap', 'Telegram']));
    await render();

    button('button.channel-go').click();

    expect(guide['choose']).toHaveBeenCalledWith(['Imap']);
  });

  it('"Später" in the selection postpones the guide', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('selection');
    await render();

    button('button.channel-later').click();

    expect(guide['postpone']).toHaveBeenCalledTimes(1);
  });

  it.each(['selection', 'channel'] as const)('the close icon of the %s view counts like "Später" and postpones the guide', async (shown) => {
    overview.set(channelSetupOverviewOf());
    view.set(shown);
    current.set('Telegram');
    await render();

    const close = button('#channel-setup-close');
    expect(close.getAttribute('aria-label')).toBe('Close (like Later)');
    close.click();

    expect(guide['postpone']).toHaveBeenCalledTimes(1);
    expect(guide['close']).not.toHaveBeenCalled();
  });

  it('the line "later" has no close icon and no button', async () => {
    overview.set(channelSetupOverviewOf());
    unconnected.set([TELEGRAM]);
    view.set('later');
    await render();

    expect(host.querySelector('#channel-setup-close')).toBeNull();
    expect(host.querySelector('#channel-setup-bubble button')).toBeNull();
  });

  it('the channel view shows progress, the help text of the current kind and the three buttons', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('channel');
    current.set('Telegram');
    progress.set({ index: 2, total: 4 });
    await render();

    expect(textOf(host.querySelector('.channel-progress'))).toBe('Channel 2 of 4: Telegram');
    expect(textOf(host.querySelector('.channel-help'))).toContain('You create the api_id and the api_hash on my.telegram.org');
    button('button.channel-open').click();
    button('button.channel-skip').click();
    button('button.channel-later').click();
    expect(guide['reopenCurrent']).toHaveBeenCalledTimes(1);
    expect(guide['skipCurrent']).toHaveBeenCalledTimes(1);
    expect(guide['postpone']).toHaveBeenCalledTimes(1);
  });

  it('the channel view shows the setup playbook between the help text and the buttons, and no other view shows it', async () => {
    overview.set(channelSetupOverviewOf());
    playbookRun.set(setupPlaybookRunOf({ step: { id: 'address', title: 'Enter the address', text: 'x', why: 'w' } }));
    view.set('channel');
    current.set('Telegram');
    await render();

    const panel = host.querySelector('app-setup-playbook-panel') as HTMLElement;
    expect(textOf(panel.querySelector('[data-testid="setup-playbook-step-title"]'))).toBe('Enter the address');
    expect(host.querySelector('.channel-help')?.compareDocumentPosition(panel)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    expect(panel.compareDocumentPosition(host.querySelector('.channel-buttons') as HTMLElement)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);

    for (const other of ['selection', 'later', 'closed'] as const) {
      view.set(other);
      await settle(fixture);
      expect(host.querySelector('app-setup-playbook-panel')).toBeNull();
    }
  });

  it('the line "later" names the chosen kinds that are not connected and goes away at the next click or key', async () => {
    unconnected.set([channelSetupEntryOf({ kind: 'Slack', nameKey: 'account-kind.slack' }), TELEGRAM]);
    view.set('later');
    await render();

    expect(textOf(host.querySelector('.channel-later-note'))).toBe('You can still connect Slack and Telegram later.');
    expect(guide['close']).not.toHaveBeenCalled();
    document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    expect(guide['close']).toHaveBeenCalledTimes(1);
    document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'Escape' }));
    expect(guide['close']).toHaveBeenCalledTimes(2);
    document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'x' }));
    expect(guide['close']).toHaveBeenCalledTimes(3);
  });

  it('keeps the line "later" while the owner only moves the focus: Tab, Shift, modifiers, arrows and focus changes', async () => {
    unconnected.set([channelSetupEntryOf({ kind: 'Slack', nameKey: 'account-kind.slack' })]);
    view.set('later');
    await render();

    for (const key of ['Tab', 'Shift', 'Control', 'Alt', 'Meta', 'ArrowDown']) {
      document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key }));
    }
    document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'c', ctrlKey: true }));
    document.body.dispatchEvent(new FocusEvent('focusin', { bubbles: true }));

    expect(guide['close']).not.toHaveBeenCalled();
    expect(textOf(host.querySelector('.channel-later-note'))).toContain('Slack');
  });

  it('a click or key outside the line "later" leaves every other view alone', async () => {
    overview.set(channelSetupOverviewOf());
    view.set('channel');
    current.set('Telegram');
    await render();

    document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    document.body.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'Tab' }));

    expect(guide['close']).not.toHaveBeenCalled();
  });

  it('the progress and the line "later" follow a language change while the bubble is open', async () => {
    overview.set(channelSetupOverviewOf({ channels: [channelSetupEntryOf({ chosen: true, done: true })] }));
    view.set('channel');
    current.set('Imap');
    progress.set({ index: 1, total: 1 });
    await render();
    expect(textOf(host.querySelector('.channel-progress'))).toBe('Channel 1 of 1: Mailbox (e-mail)');

    TestBed.inject(TranslateService).use('de');
    await settle(fixture);
    expect(textOf(host.querySelector('.channel-progress'))).toBe('Kanal 1 von 1: Postfach (E-Mail)');

    unconnected.set([channelSetupEntryOf({ kind: 'Slack', nameKey: 'account-kind.slack' }), TELEGRAM]);
    view.set('later');
    await settle(fixture);
    expect(textOf(host.querySelector('.channel-later-note'))).toBe('Später kannst du noch Slack und Telegram anbinden.');
  });

  it('a server key outside the guide\'s prefixes is not translated', async () => {
    overview.set(channelSetupOverviewOf({ channels: [{ ...TELEGRAM, helpKey: 'errors.generic' }] }));
    view.set('channel');
    current.set('Telegram');
    await render();

    expect(textOf(host.querySelector('.channel-help'))).toBe('The text for this channel is missing.');
  });

  it('an error of a call the owner started is shown also while the guide is closed, and its close button closes it', async () => {
    errorKey.set('channel-setup.error');
    await render();

    expect(textOf(host.querySelector('.channel-error'))).toBe('Distill could not load or save the channel guide. Try again.');
    button('button.channel-close').click();
    expect(guide['close']).toHaveBeenCalledTimes(1);
  });
});
