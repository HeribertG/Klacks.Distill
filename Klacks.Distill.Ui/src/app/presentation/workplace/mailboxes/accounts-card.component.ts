// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card "Konten" of the settings page: every source account (mailboxes, Slack, Telegram, WhatsApp, Signal, Mastodon, Hacker
 * News, Discourse, Misskey) with its kind, mode and state in plain words, the add button that first asks for the kind, and per account the
 * actions its kind allows (connection test, new sign-in, key or link, password and connection settings, mode, appearance, delete), each an icon with a tooltip; the
 * state and the actions live in the page services the card provides, which the dialogs share through the card's injector.
 * The supervisor's sessions of the WhatsApp and Signal accounts are read when the set of those accounts changes, after each of
 * their connection tests and after a re-link, never by a timer. A Signal account offers «Hilfsprogramm einspielen» while Distill can
 * install its helper itself, and its state and test texts then point there (watchSignalAccounts, LinkedDevicesPageService). The channel setup guide can ask the card to open the add dialog of
 * one kind (it skips the kind dialog), and the button «Kanal mit Hilfe hinzufügen» starts the guide's selection. After the sign-in of
 * a new Microsoft mailbox the list is read only once its "Open in Outlook" offer is answered (and, for "Set up now", once that second
 * sign-in is closed), so the guide, which moves on when the list changes, never opens the next channel over either dialog.
 * @param addTone - The plus is marked (attention) while the list is loaded and empty, so adding is the next step
 * @param loaded - Emits once, when the first load of the list has ended (answered or failed), so the page can scroll again after the card has grown
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, OnInit, output, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { LinkedDevicesPageService } from '../../../application/linked-devices/linked-devices-page.service';
import { MailboxActivity } from '../../../application/mailboxes/mailbox-activity.type';
import { MailboxRow } from '../../../application/mailboxes/mailbox-row.interface';
import { lastAttemptFailed, mailboxState } from '../../../application/mailboxes/mailbox-state.helper';
import { openLinksActionLabelKey, openLinksNeedsRenewal, openLinksStateKey } from '../../../application/mailboxes/open-links-state.helper';
import { MailboxesPageService } from '../../../application/mailboxes/mailboxes-page.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { SessionService } from '../../../application/session/session.service';
import { accountDotOf } from '../../../application/shared/status-dot.helper';
import { StatusDot } from '../../../application/shared/status-dot.type';
import { accountKindKey } from '../../../application/mailboxes/account-kind-key.helper';
import { LINKED_DEVICE_SIGN_IN_REQUIRED_ERROR, SIGNAL_NETWORK, WHATSAPP_NETWORK } from '../../../domain/constants/linked-devices.constants';
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND, MASTODON_KIND, MICROSOFT_AUTH_KIND, MISSKEY_KIND, SLACK_KIND, TELEGRAM_KIND } from '../../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind, linkedDeviceNetworkOf } from '../../../domain/helpers/linked-device-network.helper';
import { LinkedDeviceNetwork } from '../../../domain/models/linked-devices/linked-device-network.type';
import { accountName } from '../../../domain/helpers/account-name.helper';
import { isMicrosoftMailHost } from '../../../domain/helpers/mail-host.helper';
import { SessionState } from '../../../domain/models/session/session-state.type';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { isAccountIconKey } from '../../../domain/helpers/account-icon.helper';
import { LARGE_DIALOG } from '../../shared/dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../shared/icon-command/icon-command-tone.type';
import { StatusDotComponent } from '../../shared/status-dot/status-dot.component';
import { shownAccountName } from '../../shared/account-name/shown-account-name.helper';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { ToastService } from '../../toast/toast.service';
import { AccountIconComponent } from '../../icons/account-icon/account-icon.component';
import { ACCOUNT_COMMAND_ICONS } from './account-icons.constants';
import { SignalHelperInstallComponent } from './signal-helper-install/signal-helper-install.component';
import { connectChannelGuide } from './accounts-card-channel-guide.helper';
import { watchSignalAccounts } from './accounts-card-signal-helper.helper';
import { AccountAppearanceDialogComponent } from './account-appearance-dialog/account-appearance-dialog.component';
import { AccountKindChoice } from './account-kind-dialog/account-kind-choice.type';
import { AccountKindDialogComponent } from './account-kind-dialog/account-kind-dialog.component';
import { DeviceCodeDialogRequest } from '../../shared/device-code-dialog/device-code-dialog-request.type';
import { DeviceCodeDialogResult } from '../../shared/device-code-dialog/device-code-dialog-result.interface';
import { DeviceCodeDialogComponent } from '../../shared/device-code-dialog/device-code-dialog.component';
import { NOTE_OPEN_LINKS_DECLINED_KEY } from '../../shared/note-open-button/note-open-button.constants';
import { HackerNewsAddDialogComponent } from './hacker-news-add-dialog/hacker-news-add-dialog.component';
import { HackerNewsAddResult } from './hacker-news-add-dialog/hacker-news-add-result.interface';
import { MailboxAddDialogComponent } from './mailbox-add-dialog/mailbox-add-dialog.component';
import { MailboxAddResult } from './mailbox-add-dialog/mailbox-add-result.type';
import { openMailboxConnectionDialog, openMailboxPasswordDialog } from './accounts-card-mailbox-dialogs.helper';
import { ProcessingModeDialogComponent } from './processing-mode-dialog/processing-mode-dialog.component';
import { PROCESSING_MODE_ROW_KEYS, TELEGRAM_PROCESSING_MODE_ROW_KEYS } from './processing-mode-row-keys.constants';
import { DiscourseAddDialogComponent } from './discourse-add-dialog/discourse-add-dialog.component';
import { DiscourseAddRequest } from './discourse-add-dialog/discourse-add-request.type';
import { DiscourseAddResult } from './discourse-add-dialog/discourse-add-result.interface';
import { MisskeyAddDialogComponent } from './misskey-add-dialog/misskey-add-dialog.component';
import { MisskeyAddRequest } from './misskey-add-dialog/misskey-add-request.type';
import { MisskeyAddResult } from './misskey-add-dialog/misskey-add-result.interface';
import { MastodonAddDialogComponent } from './mastodon-add-dialog/mastodon-add-dialog.component';
import { MastodonAddResult } from './mastodon-add-dialog/mastodon-add-result.interface';
import { MastodonTokenDialogComponent } from './mastodon-token-dialog/mastodon-token-dialog.component';
import { SlackAddDialogComponent } from './slack-add-dialog/slack-add-dialog.component';
import { SlackAddResult } from './slack-add-dialog/slack-add-result.interface';
import { SlackTokenDialogComponent } from './slack-token-dialog/slack-token-dialog.component';
import { TelegramSignInDialogComponent } from './telegram-sign-in-dialog/telegram-sign-in-dialog.component';
import { TelegramSignInDialogRequest } from './telegram-sign-in-dialog/telegram-sign-in-dialog-request.type';
import { TelegramSignInDialogResult } from './telegram-sign-in-dialog/telegram-sign-in-dialog-result.interface';
import { LinkedDeviceLinkDialogComponent } from './linked-device-link-dialog/linked-device-link-dialog.component';
import { LinkedDeviceLinkRequest } from './linked-device-link-dialog/linked-device-link-request.type';
import { LinkedDeviceLinkResult } from './linked-device-link-dialog/linked-device-link-result.interface';
import { LinkedDeviceSessionComponent } from './linked-device-session/linked-device-session.component';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { SignInHaltReleaseComponent } from '../../shared/sign-in-halt-release/sign-in-halt-release.component';
import { StepBackSwitchComponent } from './step-back-switch/step-back-switch.component';
import { OpenLinksAskSwitchComponent } from './open-links-ask-switch/open-links-ask-switch.component';
import { PasswordRejectionTextPipe } from '../../shared/pipes/password-rejection-text.pipe';

const DELETE_TITLE_KEY = 'mailboxes.delete.title';
const DELETE_MESSAGE_KEY = 'mailboxes.delete.message';
const DELETE_SLACK_TITLE_KEY = 'mailboxes.delete.title-slack';
const DELETE_SLACK_MESSAGE_KEY = 'mailboxes.delete.message-slack';
const DELETE_MASTODON_TITLE_KEY = 'mailboxes.delete.title-mastodon';
const DELETE_MASTODON_MESSAGE_KEY = 'mailboxes.delete.message-mastodon';
const DELETE_DISCOURSE_TITLE_KEY = 'mailboxes.delete.title-discourse';
const DELETE_DISCOURSE_MESSAGE_KEY = 'mailboxes.delete.message-discourse';
const RECONNECT_FORUM_LABEL_KEY = 'mailboxes.action.reconnect-label';
const RECONNECT_MISSKEY_LABEL_KEY = 'mailboxes.action.reconnect-misskey-label';
const RENEW_TOKEN_LABEL_KEY = 'mailboxes.action.renew-token-label';
const DELETE_MISSKEY_TITLE_KEY = 'mailboxes.delete.title-misskey';
const DELETE_MISSKEY_MESSAGE_KEY = 'mailboxes.delete.message-misskey';
const DELETE_HACKER_NEWS_TITLE_KEY = 'mailboxes.delete.title-hacker-news';
const DELETE_HACKER_NEWS_MESSAGE_KEY = 'mailboxes.delete.message-hacker-news';
const DELETE_TELEGRAM_TITLE_KEY = 'mailboxes.delete.title-telegram';
const DELETE_TELEGRAM_MESSAGE_KEY = 'mailboxes.delete.message-telegram';
const DELETE_LINKED_DEVICE_TITLE_KEY = 'mailboxes.delete.title-linked-device';
const DELETE_LINKED_DEVICE_MESSAGE_KEY = 'mailboxes.delete.message-linked-device';
const LINKED_DEVICE_MODE_KEY = 'mailboxes.mode.linked-device';
const LINKED_DEVICE_DIALOG_TITLE_ID = 'linked-device-title';
const LINKED_DEVICE_ADDED_KEY = 'linked-device.added';
const LINKED_DEVICE_RENEWED_KEY = 'linked-device.renewed';
const TESTING_ACTIVITY: MailboxActivity = 'testing';
const ID_SEPARATOR = ',';
const DELETE_UNKNOWN_MESSAGE_KEY = 'mailboxes.delete.message-unknown';
const UNKNOWN_MODE_KEY = 'mailboxes.mode.unknown';
const STALE_ERROR_KEY = 'mailboxes.stale-error';
const SLACK_STALE_ERROR_KEY = 'mailboxes.stale-error-slack';
const DELETE_CONFIRM_KEY = 'mailboxes.delete.confirm';
const DELETE_DONE_KEY = 'mailboxes.delete.done';
const SWITCH_TITLE_KEY = 'mailboxes.switch-microsoft.title';
const SWITCH_MESSAGE_KEY = 'mailboxes.switch-microsoft.message';
const SWITCH_CONFIRM_KEY = 'mailboxes.switch-microsoft.confirm';
const SIGN_IN_ADDED_KEY = 'device-code.added';
const SIGN_IN_RENEWED_KEY = 'device-code.renewed';
const OPEN_LINKS_DONE_KEY = 'device-code.open-links-done';
const SESSION_ENDED: SessionState = 'SignedOut';
const ADD_DIALOG_TITLE_ID = 'mailbox-add-title';
const SIGN_IN_DIALOG_TITLE_ID = 'device-code-title';
const KIND_DIALOG_TITLE_ID = 'account-kind-title';
const SLACK_ADD_DIALOG_TITLE_ID = 'slack-add-title';
const SLACK_TOKEN_DIALOG_TITLE_ID = 'slack-token-title';
const MASTODON_ADD_DIALOG_TITLE_ID = 'mastodon-add-title';
const MASTODON_TOKEN_DIALOG_TITLE_ID = 'mastodon-token-title';
const HACKER_NEWS_ADD_DIALOG_TITLE_ID = 'hacker-news-add-title';
const DISCOURSE_ADD_DIALOG_TITLE_ID = 'discourse-add-title';
const DISCOURSE_ADDED_KEY = 'discourse-add.added';
const MISSKEY_ADD_DIALOG_TITLE_ID = 'misskey-add-title';
const MISSKEY_ADDED_KEY = 'misskey-add.added';
const HACKER_NEWS_ADDED_KEY = 'hacker-news-add.added';
const MASTODON_ADDED_KEY = 'mastodon-add.added';
const PROCESSING_MODE_DIALOG_TITLE_ID = 'processing-mode-title';
const APPEARANCE_DIALOG_TITLE_ID = 'account-appearance-title';
const SLACK_ADDED_KEY = 'slack-add.added';
const TELEGRAM_DIALOG_TITLE_ID = 'telegram-sign-in-title';
const TELEGRAM_ADDED_KEY = 'telegram-sign-in.added';
const TELEGRAM_RENEWED_KEY = 'telegram-sign-in.renewed';
const SLACK_CHOICE: AccountKindChoice = 'slack';
const TELEGRAM_CHOICE: AccountKindChoice = 'telegram';
const MASTODON_CHOICE: AccountKindChoice = 'mastodon';
const HACKER_NEWS_CHOICE: AccountKindChoice = 'hacker-news';
const DISCOURSE_CHOICE: AccountKindChoice = 'discourse';
const MISSKEY_CHOICE: AccountKindChoice = 'misskey';
const LINKED_DEVICE_CHOICES: Readonly<Partial<Record<AccountKindChoice, LinkedDeviceNetwork>>> = { whatsapp: WHATSAPP_NETWORK, signal: SIGNAL_NETWORK };

@Component({
  selector: 'app-accounts-card',
  imports: [
    TranslateModule,
    FaIconComponent,
    TimestampPipe,
    ShownAccountNamePipe,
    AccountIconComponent,
    IconCommandDirective,
    StatusDotComponent,
    LinkedDeviceSessionComponent,
    ExplanationComponent,
    StepBackSwitchComponent,
    OpenLinksAskSwitchComponent,
    SignalHelperInstallComponent,
    SignInHaltReleaseComponent,
    PasswordRejectionTextPipe,
  ],
  providers: [MailboxesPageService, LinkedDevicesPageService],
  templateUrl: './accounts-card.component.html',
  styleUrl: './accounts-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountsCardComponent implements OnInit {
  protected readonly page = inject(MailboxesPageService);
  protected readonly linkedDevices = inject(LinkedDevicesPageService);
  protected readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly linkedDeviceIds = computed(() =>
    this.page
      .accounts()
      .filter((account) => this.isLinkedDevice(account))
      .map((account) => account.id)
      .join(ID_SEPARATOR),
  );
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = ACCOUNT_COMMAND_ICONS;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly session = inject(SessionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly addButton = viewChild.required('addButton', { read: ElementRef<HTMLButtonElement> });

  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.accounts().length === 0 && !this.page.loading() && this.page.loadErrorKey() === null ? 'attention' : 'default',
  );
  protected readonly rows = computed<readonly MailboxRow[]>(() =>
    this.page.accounts().map((account) => ({ account, state: mailboxState(account), lastAttemptFailed: lastAttemptFailed(account) })),
  );

  readonly loaded = output<void>();

  constructor() {
    let seenLoading = false;
    let announced = false;
    effect(() => {
      const loading = this.page.loading();
      if (loading) {
        seenLoading = true;
      } else if (seenLoading && !announced) {
        announced = true;
        this.loaded.emit();
      }
    });
    effect(() => {
      if (this.linkedDeviceIds() !== '') untracked(() => this.linkedDevices.loadSessions());
    });
    watchSignalAccounts(this.page.accounts, this.linkedDevices);
    let testing: ReadonlySet<string> = new Set();
    effect(() => {
      const activity = this.page.activity();
      const now = new Set(Object.keys(activity).filter((id) => activity[id] === TESTING_ACTIVITY));
      const ended = [...testing].filter((id) => !now.has(id));
      testing = now;
      const linkedIds = untracked(() => this.linkedDeviceIds()).split(ID_SEPARATOR);
      if (ended.some((id) => linkedIds.includes(id))) untracked(() => this.linkedDevices.loadSessions());
    });
    connectChannelGuide(this.channelGuide, this.page.accounts, this.page.answered, (choice) => this.addOfKind(choice));
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected dotOf(account: SourceAccountSummary): StatusDot {
    return accountDotOf(account);
  }

  protected isSlack(account: SourceAccountSummary): boolean {
    return account.kind === SLACK_KIND;
  }

  protected isTelegram(account: SourceAccountSummary): boolean {
    return account.kind === TELEGRAM_KIND;
  }

  protected isMastodon(account: SourceAccountSummary): boolean {
    return account.kind === MASTODON_KIND;
  }

  protected isHackerNews(account: SourceAccountSummary): boolean {
    return account.kind === HACKER_NEWS_KIND;
  }

  protected isDiscourse(account: SourceAccountSummary): boolean {
    return account.kind === DISCOURSE_KIND;
  }

  protected isMisskey(account: SourceAccountSummary): boolean {
    return account.kind === MISSKEY_KIND;
  }

  protected isLinkedDevice(account: SourceAccountSummary): boolean {
    return isLinkedDeviceKind(account.kind);
  }

  protected isChat(account: SourceAccountSummary): boolean {
    return (
      this.isSlack(account) ||
      this.isTelegram(account) ||
      this.isLinkedDevice(account) ||
      this.isMastodon(account) ||
      this.isHackerNews(account) ||
      this.isDiscourse(account) ||
      this.isMisskey(account)
    );
  }

  protected needsRelink(account: SourceAccountSummary): boolean {
    return account.needsSignIn || account.lastError === LINKED_DEVICE_SIGN_IN_REQUIRED_ERROR;
  }

  protected restartsStopped(account: SourceAccountSummary): boolean {
    return this.linkedDevices.sessionOf(account.id)?.restartsStopped === true;
  }

  protected hasKey(account: SourceAccountSummary): boolean {
    return this.isSlack(account) || this.isMastodon(account) || this.isDiscourse(account) || this.isMisskey(account);
  }

  protected renewLabelKey(account: SourceAccountSummary): string {
    if (this.isDiscourse(account)) return RECONNECT_FORUM_LABEL_KEY;
    return this.isMisskey(account) ? RECONNECT_MISSKEY_LABEL_KEY : RENEW_TOKEN_LABEL_KEY;
  }

  protected modeKey(account: SourceAccountSummary): string {
    if (this.isLinkedDevice(account)) return LINKED_DEVICE_MODE_KEY;
    const keys = this.isTelegram(account) ? TELEGRAM_PROCESSING_MODE_ROW_KEYS : PROCESSING_MODE_ROW_KEYS;
    const mode = account.processingMode;
    return Object.hasOwn(keys, mode) ? keys[mode] : UNKNOWN_MODE_KEY;
  }

  protected isMail(account: SourceAccountSummary): boolean {
    return account.kind === MAIL_KIND;
  }

  protected staleErrorKey(account: SourceAccountSummary): string {
    return this.isMail(account) ? STALE_ERROR_KEY : SLACK_STALE_ERROR_KEY;
  }

  protected nameOf(account: SourceAccountSummary): string | null {
    return accountName(account);
  }

  protected isMicrosoft(account: SourceAccountSummary): boolean {
    return account.authKind === MICROSOFT_AUTH_KIND;
  }

  protected kindKey(account: SourceAccountSummary): string {
    return accountKindKey(account);
  }

  protected isBusy(account: SourceAccountSummary): boolean {
    return this.page.activity()[account.id] !== undefined;
  }

  protected isChecking(account: SourceAccountSummary): boolean {
    const activity = this.page.activity()[account.id];
    return activity === 'testing' || activity === 'saving-password' || activity === 'saving-connection';
  }

  protected test(account: SourceAccountSummary): void {
    this.page.test(account.id);
  }

  protected add(): void {
    this.page.clearActionError();
    openGuardedDialog(this.modal, AccountKindDialogComponent, { injector: this.injector, titleId: KIND_DIALOG_TITLE_ID }).result.then(
      (choice: AccountKindChoice) => this.addOfKind(choice),
      () => undefined,
    );
  }

  private addOfKind(choice: AccountKindChoice): void {
    if (this.page.gone()) return;
    this.addButton().nativeElement.focus();
    const network = LINKED_DEVICE_CHOICES[choice];
    if (network !== undefined) {
      this.openLinkedDevice({ mode: 'new', network });
    } else if (choice === SLACK_CHOICE) {
      this.addSlack();
    } else if (choice === TELEGRAM_CHOICE) {
      this.openTelegram({ mode: 'new' });
    } else if (choice === MASTODON_CHOICE) {
      this.addMastodon();
    } else if (choice === HACKER_NEWS_CHOICE) {
      this.addHackerNews();
    } else if (choice === DISCOURSE_CHOICE) {
      this.addDiscourse();
    } else if (choice === MISSKEY_CHOICE) {
      this.addMisskey();
    } else {
      this.addMailbox();
    }
  }

  protected signInAgainTelegram(account: SourceAccountSummary): void {
    this.page.clearActionError();
    this.openTelegram({ mode: 'renew', accountId: account.id, displayName: this.shownName(account) });
  }

  private openTelegram(request: TelegramSignInDialogRequest): void {
    const dialog = openGuardedDialog(this.modal, TelegramSignInDialogComponent, {
      injector: this.injector,
      titleId: TELEGRAM_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (signIn) => signIn.allowDismiss(),
      configure: (signIn) => signIn.configure(request),
    });
    dialog.result.then(
      (result: TelegramSignInDialogResult) => this.afterTelegram(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterTelegram(result: TelegramSignInDialogResult): void {
    const key = result.renewed ? TELEGRAM_RENEWED_KEY : TELEGRAM_ADDED_KEY;
    this.toast.showSuccess(this.translate.instant(key, { name: shownAccountName(result.displayName, this.translate) }));
    if (!this.page.gone()) this.page.load();
  }

  protected relink(account: SourceAccountSummary): void {
    const network = linkedDeviceNetworkOf(account.kind);
    if (network === null) return;
    this.page.clearActionError();
    this.openLinkedDevice({ mode: 'relink', network, accountId: account.id, displayName: this.shownName(account) });
  }

  protected restartHelper(account: SourceAccountSummary): void {
    this.page.clearActionError();
    this.linkedDevices.restart(account.id);
  }

  private openLinkedDevice(request: LinkedDeviceLinkRequest): void {
    const dialog = openGuardedDialog(this.modal, LinkedDeviceLinkDialogComponent, {
      injector: this.injector,
      titleId: LINKED_DEVICE_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (linkDialog) => linkDialog.allowDismiss(),
      configure: (linkDialog) => linkDialog.configure(request),
    });
    dialog.result.then(
      (result: LinkedDeviceLinkResult) => this.afterLinkedDevice(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterLinkedDevice(result: LinkedDeviceLinkResult): void {
    const key = result.renewed ? LINKED_DEVICE_RENEWED_KEY : LINKED_DEVICE_ADDED_KEY;
    this.toast.showSuccess(this.translate.instant(key, { name: shownAccountName(result.displayName, this.translate) }));
    if (this.page.gone()) return;
    this.page.load();
    if (result.renewed) this.linkedDevices.loadSessions();
  }

  private addSlack(): void {
    const dialog = openGuardedDialog(this.modal, SlackAddDialogComponent, {
      injector: this.injector,
      titleId: SLACK_ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (slackAdd) => slackAdd.allowDismiss(),
    });
    dialog.result.then(
      (result: SlackAddResult) => this.afterSlackAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterSlackAdd(result: SlackAddResult): void {
    const name = shownAccountName(result.displayName, this.translate);
    this.toast.showSuccess(this.translate.instant(SLACK_ADDED_KEY, { name }));
    if (!this.page.gone()) this.page.load();
  }

  private addMastodon(): void {
    const dialog = openGuardedDialog(this.modal, MastodonAddDialogComponent, {
      injector: this.injector,
      titleId: MASTODON_ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (mastodonAdd) => mastodonAdd.allowDismiss(),
    });
    dialog.result.then(
      (result: MastodonAddResult) => this.afterMastodonAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterMastodonAdd(result: MastodonAddResult): void {
    this.toast.showSuccess(this.translate.instant(MASTODON_ADDED_KEY, { name: result.displayName }));
    if (!this.page.gone()) this.page.load();
  }

  private addDiscourse(): void {
    this.openDiscourse({ mode: 'new' }).result.then(
      (result: DiscourseAddResult) => this.afterDiscourseAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private openDiscourse(request: DiscourseAddRequest): NgbModalRef {
    return openGuardedDialog(this.modal, DiscourseAddDialogComponent, {
      injector: this.injector,
      titleId: DISCOURSE_ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (discourseAdd) => discourseAdd.allowDismiss(),
      configure: (discourseAdd) => discourseAdd.configure(request),
    });
  }

  private afterDiscourseAdd(result: DiscourseAddResult): void {
    if (result.renewed) {
      this.afterTokenRenewed(result.accountId);
      return;
    }
    this.toast.showSuccess(this.translate.instant(DISCOURSE_ADDED_KEY, { name: shownAccountName(result.displayName, this.translate) }));
    if (!this.page.gone()) this.page.load();
  }

  private addMisskey(): void {
    this.openMisskey({ mode: 'new' }).result.then(
      (result: MisskeyAddResult) => this.afterMisskeyAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private openMisskey(request: MisskeyAddRequest): NgbModalRef {
    return openGuardedDialog(this.modal, MisskeyAddDialogComponent, {
      injector: this.injector,
      titleId: MISSKEY_ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (misskeyAdd) => misskeyAdd.allowDismiss(),
      configure: (misskeyAdd) => misskeyAdd.configure(request),
    });
  }

  private afterMisskeyAdd(result: MisskeyAddResult): void {
    if (result.renewed) {
      this.afterTokenRenewed(result.accountId);
      return;
    }
    this.toast.showSuccess(this.translate.instant(MISSKEY_ADDED_KEY, { name: shownAccountName(result.displayName, this.translate) }));
    if (!this.page.gone()) this.page.load();
  }

  private addHackerNews(): void {
    const dialog = openGuardedDialog(this.modal, HackerNewsAddDialogComponent, {
      injector: this.injector,
      titleId: HACKER_NEWS_ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (hackerNewsAdd) => hackerNewsAdd.allowDismiss(),
    });
    dialog.result.then(
      (result: HackerNewsAddResult) => this.afterHackerNewsAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterHackerNewsAdd(result: HackerNewsAddResult): void {
    this.toast.showSuccess(this.translate.instant(HACKER_NEWS_ADDED_KEY, { name: shownAccountName(result.displayName, this.translate) }));
    if (!this.page.gone()) this.page.load();
  }

  private addMailbox(): void {
    const dialog = openGuardedDialog(this.modal, MailboxAddDialogComponent, {
      injector: this.injector,
      titleId: ADD_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
    });
    dialog.result.then(
      (result: MailboxAddResult) => this.afterAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  protected signInAgain(account: SourceAccountSummary): void {
    this.page.clearActionError();
    this.openSignIn({ mode: 'renew', accountId: account.id, displayName: account.displayName });
  }

  protected setUpOpenLinks(account: SourceAccountSummary): void {
    this.page.clearActionError();
    this.openSignIn({ mode: 'open-links', accountId: account.id, displayName: account.displayName });
  }

  protected openLinksStateKey(account: SourceAccountSummary): string {
    return openLinksStateKey(account.mailOpenLinkState, account.mailOpenLinksDeclined === true);
  }

  protected openLinksLabelKey(account: SourceAccountSummary): string {
    return openLinksActionLabelKey(account.mailOpenLinkState, account.needsSignIn);
  }

  protected openLinksNeedRenewal(account: SourceAccountSummary): boolean {
    return openLinksNeedsRenewal(account.mailOpenLinkState);
  }

  protected changePassword(account: SourceAccountSummary): void {
    openMailboxPasswordDialog(this.modal, this.injector, {
      accountId: account.id,
      displayName: account.displayName,
      userName: account.userName,
      host: account.host,
    });
  }

  protected editConnection(account: SourceAccountSummary): void {
    openMailboxConnectionDialog(this.modal, this.injector, account);
  }

  protected renewToken(account: SourceAccountSummary): void {
    this.page.clearActionError();
    const target = { accountId: account.id, displayName: this.shownName(account) };
    if (this.isDiscourse(account)) {
      this.openDiscourse({ mode: 'renew', ...target, forum: account.host }).result.then(
        (result: DiscourseAddResult) => this.afterDiscourseAdd(result),
        () => this.reloadUnlessSignedOut(),
      );
      return;
    }
    if (this.isMisskey(account)) {
      this.openMisskey({ mode: 'renew', ...target, server: account.host }).result.then(
        (result: MisskeyAddResult) => this.afterMisskeyAdd(result),
        () => this.reloadUnlessSignedOut(),
      );
      return;
    }
    const dialog = this.isMastodon(account)
      ? openGuardedDialog(this.modal, MastodonTokenDialogComponent, {
          injector: this.injector,
          titleId: MASTODON_TOKEN_DIALOG_TITLE_ID,
          configure: (renewal) => renewal.configure(target),
        })
      : openGuardedDialog(this.modal, SlackTokenDialogComponent, {
          injector: this.injector,
          titleId: SLACK_TOKEN_DIALOG_TITLE_ID,
          configure: (renewal) => renewal.configure(target),
        });
    dialog.result.then(
      () => this.afterTokenRenewed(account.id),
      () => undefined,
    );
  }

  private afterTokenRenewed(accountId: string): void {
    if (!this.page.gone()) this.page.testAfterKeyRenewal(accountId);
  }

  protected changeMode(account: SourceAccountSummary): void {
    this.page.clearActionError();
    openGuardedDialog(this.modal, ProcessingModeDialogComponent, {
      injector: this.injector,
      titleId: PROCESSING_MODE_DIALOG_TITLE_ID,
      configure: (dialog) =>
        dialog.configure({
          accountId: account.id,
          displayName: this.shownName(account),
          kind: account.kind,
          mode: account.processingMode,
          notifyPreviewEnabled: account.notifyPreviewEnabled,
          includeBotMessages: account.includeBotMessages,
          aiAllowed: account.aiAllowed && !this.isLinkedDevice(account),
        }),
    });
  }

  protected changeAppearance(account: SourceAccountSummary): void {
    this.page.clearActionError();
    openGuardedDialog(this.modal, AccountAppearanceDialogComponent, {
      injector: this.injector,
      titleId: APPEARANCE_DIALOG_TITLE_ID,
      configure: (dialog) =>
        dialog.configure({
          accountId: account.id,
          shownName: this.shownName(account),
          name: this.nameOf(account) ?? '',
          kind: account.kind,
          iconKey: isAccountIconKey(account.iconKey) ? account.iconKey : null,
        }),
    });
  }

  protected onMicrosoftServer(account: SourceAccountSummary): boolean {
    return isMicrosoftMailHost(account.host);
  }

  protected remove(account: SourceAccountSummary): void {
    const [titleKey, messageKey] = this.deleteKeys(account);
    const name = this.shownName(account);
    this.confirm(titleKey, messageKey, DELETE_CONFIRM_KEY, name).then(
      () => this.delete(account, () => this.toast.showSuccess(this.translate.instant(DELETE_DONE_KEY, { name }))),
      () => undefined,
    );
  }

  private deleteKeys(account: SourceAccountSummary): readonly [string, string] {
    if (this.isSlack(account)) return [DELETE_SLACK_TITLE_KEY, DELETE_SLACK_MESSAGE_KEY];
    if (this.isMastodon(account)) return [DELETE_MASTODON_TITLE_KEY, DELETE_MASTODON_MESSAGE_KEY];
    if (this.isDiscourse(account)) return [DELETE_DISCOURSE_TITLE_KEY, DELETE_DISCOURSE_MESSAGE_KEY];
    if (this.isMisskey(account)) return [DELETE_MISSKEY_TITLE_KEY, DELETE_MISSKEY_MESSAGE_KEY];
    if (this.isHackerNews(account)) return [DELETE_HACKER_NEWS_TITLE_KEY, DELETE_HACKER_NEWS_MESSAGE_KEY];
    if (this.isTelegram(account)) return [DELETE_TELEGRAM_TITLE_KEY, DELETE_TELEGRAM_MESSAGE_KEY];
    if (this.isLinkedDevice(account)) return [DELETE_LINKED_DEVICE_TITLE_KEY, DELETE_LINKED_DEVICE_MESSAGE_KEY];
    return this.isMail(account) ? [DELETE_TITLE_KEY, DELETE_MESSAGE_KEY] : [DELETE_CONFIRM_KEY, DELETE_UNKNOWN_MESSAGE_KEY];
  }

  protected switchToMicrosoft(account: SourceAccountSummary): void {
    this.page
      .microsoftSignInReady(account.userName)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((ready) => {
        if (ready) this.confirmSwitch(account);
      });
  }

  private confirmSwitch(account: SourceAccountSummary): void {
    this.confirm(SWITCH_TITLE_KEY, SWITCH_MESSAGE_KEY, SWITCH_CONFIRM_KEY, account.displayName).then(
      () =>
        this.delete(account, () =>
          this.openSignIn({ mode: 'new', displayName: account.displayName, mailboxAddress: account.userName }),
        ),
      () => undefined,
    );
  }

  private confirm(titleKey: string, messageKey: string, confirmKey: string, name: string): Promise<unknown> {
    return openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (dialog) => dialog.configure({ titleKey, message: this.translate.instant(messageKey, { name }), confirmKey }),
    }).result;
  }

  private shownName(account: SourceAccountSummary): string {
    return shownAccountName(this.nameOf(account), this.translate);
  }

  private afterAdd(result: MailboxAddResult): void {
    if (this.page.gone()) return;
    this.page.load();
    if (result.outcome === 'microsoft') {
      this.openSignIn({ mode: 'new', displayName: result.displayName, mailboxAddress: result.mailboxAddress });
    } else if (result.outcome === 'change-password') {
      const { accountId, displayName, userName, host } = result;
      openMailboxPasswordDialog(this.modal, this.injector, { accountId, displayName, userName, host });
    }
  }

  private openSignIn(request: DeviceCodeDialogRequest): void {
    const dialog = openGuardedDialog(this.modal, DeviceCodeDialogComponent, {
      injector: this.injector,
      titleId: SIGN_IN_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (signIn) => signIn.allowDismiss(),
      configure: (signIn) => signIn.configure(request),
    });
    dialog.result.then(
      (result: DeviceCodeDialogResult) => this.afterSignIn(request, result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterSignIn(request: DeviceCodeDialogRequest, result: DeviceCodeDialogResult): void {
    const completion = result.completion;
    if (completion !== null) {
      const key = request.mode === 'open-links' ? OPEN_LINKS_DONE_KEY : completion.renewed ? SIGN_IN_RENEWED_KEY : SIGN_IN_ADDED_KEY;
      this.toast.showSuccess(this.translate.instant(key, { name: request.displayName }));
    }
    if (result.followUp === 'declined-open-links') {
      this.toast.showSuccess(this.translate.instant(NOTE_OPEN_LINKS_DECLINED_KEY, { name: request.displayName }));
    }
    if (this.page.gone()) return;
    if (result.followUp === 'set-up-open-links' && completion !== null) {
      this.openSignIn({ mode: 'open-links', accountId: completion.accountId, displayName: request.displayName });
    } else if (result.testConnection && completion !== null) {
      this.page.test(completion.accountId);
    } else {
      this.page.load();
    }
  }

  private reloadUnlessSignedOut(): void {
    if (!this.sessionEnded() && !this.page.gone()) this.page.load();
  }

  private sessionEnded(): boolean {
    return this.session.state() === SESSION_ENDED;
  }

  private delete(account: SourceAccountSummary, afterRemoved: () => void): void {
    this.page
      .remove(account.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((removed) => {
        if (removed) afterRemoved();
      });
  }
}
