// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that links a WhatsApp or Signal account to Distill as an additional device of the owner's phone, or links a stored account
 * again after the device was removed on the phone. Step one (a new account) says honestly what Distill reads, that it never sends
 * anything, that nothing goes to an AI, and the risks of an unofficial program (WhatsApp may restrict or ban the account; Signal
 * shows "delivered" as soon as Distill received a message), advises a second number first, and asks to confirm that it was
 * understood; WhatsApp also asks to confirm that it is not a WhatsApp Business account (the API refuses a link without it). The way
 * to link is a QR code (the normal way); WhatsApp also offers a pairing code typed into the phone, which needs the phone number and
 * may list the device on the phone as "Chrome (Windows)" (WhatsApp prescribes that label for this way). A re-link asks only for the
 * way. There is no AI choice: these accounts are always "only notify". Step two shows the QR code (drawn in the page) or the pairing
 * code only while the link is in its step, the time the link is still valid (outside the live region) and the state in a live
 * region; the QR string and the code are never copied, logged, put into a title, a label or an address. Retry and restart are icons
 * with a tooltip. Closing while a link runs cancels it first; the API may need up to 10 s for that (it unlinks a device the phone has
 * already linked), and the dialog says so and closes when it is done. While a start request is open, closing waits for its answer,
 * so the one link place of the API is given back. When the session ends or the page behind the dialog ends, the dialog closes by
 * itself. Open it with openGuardedDialog, the page's injector, a static backdrop, dismissWhenOwnerEnds false and
 * canLeave = allowDismiss(), and configure() it.
 * @param request - New account of a network or the re-link of a stored account; set by configure()
 * @param understood - True once the owner confirmed that he read the explanation
 * @param notBusiness - True once the owner confirmed that the WhatsApp account is not a Business account
 * @param displayName - The typed name of a new account; empty = the name of the network
 * @param method - QR code or pairing code
 * @param phone - The typed phone number for a pairing code (a secret: only sent, never stored elsewhere)
 * @param formErrorKey - i18n key of a problem of the form found before sending; null when there is none
 * @param closing - True when closing was asked while a request or a link was open
 * @param linkShown - True once the owner sent the form, so a restart keeps showing the link step while it starts again
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { LinkedDeviceLinkService } from '../../../../application/linked-devices/linked-device-link.service';
import { LINK_RESTARTABLE_KEYS } from '../../../../application/linked-devices/linked-device-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { LinkedDeviceConstants, WHATSAPP_NETWORK } from '../../../../domain/constants/linked-devices.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { countdownText } from '../../../../domain/helpers/countdown.helper';
import { linkedDevicePhoneErrorKey, linkedDevicePhoneOf } from '../../../../domain/helpers/linked-device-phone.helper';
import { LinkMethod } from '../../../../domain/models/linked-devices/link-method.type';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { QrCodeComponent } from '../../../shared/qr-code/qr-code.component';
import { LINKED_DEVICE_LINK_ICONS } from './linked-device-link-icons.constants';
import { LinkedDeviceLinkRequest } from './linked-device-link-request.type';
import { LinkedDeviceLinkResult } from './linked-device-link-result.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

type LinkDialogStep = 'form' | 'link' | 'done';

const QR_METHOD: LinkMethod = 'Qr';
const CODE_METHOD: LinkMethod = 'Code';
const HEADING_ID = 'linked-device-heading';
const FINISH_ID = 'linked-device-finish';
const PHONE_ID = 'linked-device-phone';
const UNDERSTOOD_REQUIRED_KEY = 'linked-device.form.understood-required';
const NOT_BUSINESS_REQUIRED_KEY = 'linked-device.form.not-business-required';
const STARTING_KEY = 'linked-device.status.starting';
const WAITING_KEY = 'linked-device.status.waiting';
const STEP_KEY = 'linked-device.status.step';
const RETRYING_KEY = 'linked-device.status.retrying';
const CANCELLING_KEY = 'linked-device.status.cancelling';
const CLOSING_KEY = 'linked-device.status.closing';

@Component({
  selector: 'app-linked-device-link-dialog',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, QrCodeComponent, ExplanationComponent],
  providers: [LinkedDeviceLinkService],
  templateUrl: './linked-device-link-dialog.component.html',
  styleUrl: './linked-device-link-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LinkedDeviceLinkDialogComponent {
  readonly link = inject(LinkedDeviceLinkService);
  readonly icons = LINKED_DEVICE_LINK_ICONS;
  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly cancelSeconds = LinkedDeviceConstants.CANCEL_MAX_SECONDS;
  readonly qrMethod = QR_METHOD;
  readonly codeMethod = CODE_METHOD;
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private left = false;
  private sentName = '';

  readonly request = signal<LinkedDeviceLinkRequest>({ mode: 'new', network: WHATSAPP_NETWORK });
  readonly understood = signal(false);
  readonly notBusiness = signal(false);
  readonly displayName = signal('');
  readonly method = signal<LinkMethod>(QR_METHOD);
  readonly phone = signal('');
  readonly formErrorKey = signal<string | null>(null);
  readonly closing = signal(false);
  private readonly linkShown = signal(false);

  readonly whatsApp = computed(() => this.request().network === WHATSAPP_NETWORK);
  readonly relink = computed(() => this.request().mode === 'relink');
  readonly network = computed(() => this.request().network);
  readonly busy = computed(() => this.link.phase() === 'starting' || this.link.phase() === 'cancelling');
  readonly step = computed<LinkDialogStep>(() => {
    const phase = this.link.phase();
    if (phase === 'done') return 'done';
    const onForm = phase === 'idle' || (phase === 'starting' && !this.linkShown());
    return onForm ? 'form' : 'link';
  });
  readonly countdown = computed(() => countdownText(this.link.remainingSeconds()));
  readonly countdownShown = this.link.pending;
  readonly statusKey = computed(() => {
    if (this.link.phase() === 'cancelling') return CANCELLING_KEY;
    if (this.closing()) return CLOSING_KEY;
    switch (this.link.phase()) {
      case 'starting':
        return STARTING_KEY;
      case 'waiting':
        return this.link.failures() > 0 ? RETRYING_KEY : WAITING_KEY;
      case 'step':
        return this.link.failures() > 0 ? RETRYING_KEY : STEP_KEY;
      default:
        return this.link.messageKey();
    }
  });
  readonly canRestart = computed(() => {
    const key = this.link.messageKey();
    return this.link.phase() === 'failed' && key !== null && LINK_RESTARTABLE_KEYS.includes(key);
  });

  constructor() {
    effect(() => {
      const sessionEnded = this.link.phase() === 'failed' && this.link.messageKey() === null;
      if (sessionEnded) untracked(() => this.leave());
    });
    effect(() => {
      const phase = this.link.phase();
      if (!this.closing() || phase === 'starting') return;
      if (this.link.pending()) {
        untracked(() => this.link.cancel());
      } else if (phase !== 'cancelling') {
        untracked(() => this.leave());
      }
    });
    effect(() => {
      if (this.page.gone()) untracked(() => this.cancel());
    });
    effect(() => {
      const step = this.step();
      if (step === 'form') return;
      untracked(() =>
        afterNextRender(() => this.hostElement.querySelector<HTMLElement>(`#${step === 'done' ? FINISH_ID : HEADING_ID}`)?.focus(), {
          injector: this.injector,
        }),
      );
    });
  }

  configure(request: LinkedDeviceLinkRequest): void {
    this.request.set(request);
  }

  setUnderstood(value: boolean): void {
    this.understood.set(value);
    this.formErrorKey.set(null);
  }

  setNotBusiness(value: boolean): void {
    this.notBusiness.set(value);
    this.formErrorKey.set(null);
  }

  setMethod(value: LinkMethod): void {
    this.method.set(value);
    this.formErrorKey.set(null);
    this.link.clearRefusal();
  }

  setPhone(value: string): void {
    this.phone.set(value);
    this.formErrorKey.set(null);
    this.link.clearRefusal();
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.step() !== 'form' || this.busy()) return;
    this.link.clearRefusal();
    const problem = this.formProblem();
    this.formErrorKey.set(problem);
    if (problem !== null) {
      if (this.usesCode()) this.hostElement.querySelector<HTMLElement>(`#${PHONE_ID}`)?.focus();
      return;
    }
    this.linkShown.set(false);
    this.startLink();
  }

  restart(): void {
    this.linkShown.set(true);
    this.startLink();
  }

  allowDismiss(): boolean {
    if (this.link.completion() !== null) {
      this.leave();
      return false;
    }
    const phase = this.link.phase();
    if (phase !== 'starting' && !this.link.pending() && phase !== 'cancelling') return true;
    this.closing.set(true);
    return false;
  }

  cancel(): void {
    if (this.link.completion() !== null) {
      this.leave();
      return;
    }
    this.closing.set(true);
  }

  finish(): void {
    this.leave();
  }

  private usesCode(): boolean {
    return this.whatsApp() && this.method() === CODE_METHOD;
  }

  private formProblem(): string | null {
    if (!this.relink() && !this.understood()) return UNDERSTOOD_REQUIRED_KEY;
    if (!this.relink() && this.whatsApp() && !this.notBusiness()) return NOT_BUSINESS_REQUIRED_KEY;
    return this.usesCode() ? linkedDevicePhoneErrorKey(this.phone()) : null;
  }

  private startLink(): void {
    const method = this.usesCode() ? CODE_METHOD : QR_METHOD;
    const phone = method === CODE_METHOD ? linkedDevicePhoneOf(this.phone()) : null;
    const withPhone = phone === null ? {} : { phone };
    const request = this.request();
    if (request.mode === 'relink') {
      this.link.startRelink(request.accountId, request.network, { method, ...withPhone });
      return;
    }
    const name = this.displayName().trim();
    this.sentName = name;
    this.link.startNew({
      network: request.network,
      method,
      ...withPhone,
      ...(name === '' ? {} : { displayName: name }),
      notBusinessConfirmed: this.whatsApp() && this.notBusiness(),
    });
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    const completion = this.link.completion();
    if (completion !== null) {
      this.activeModal.close(this.resultOf(completion.accountId, completion.renewed));
    } else {
      this.activeModal.dismiss();
    }
  }

  private resultOf(accountId: string, renewed: boolean): LinkedDeviceLinkResult {
    const request = this.request();
    if (request.mode === 'relink') return { accountId, displayName: request.displayName, renewed: true };
    return { accountId, displayName: this.sentName !== '' ? this.sentName : request.network, renewed };
  }
}
