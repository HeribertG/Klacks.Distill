// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Telegram account, or signs an existing one in again, for someone without technical knowledge.
 *
 * Screens of a new account:
 * - intro: what Distill reads and leaves out, what it never does, no AI, the preview, the extra device, the full access of the
 *   sign-in, and the risk; going on needs the tick "read and understood";
 * - access: the steps on my.telegram.org, with a fixed link opening a new tab without opener and referrer;
 * - entry: api_id, api_hash (a plain text field, never a password field, that browsers and password managers leave alone) and
 *   an optional name;
 * - phone: the phone number;
 * - code: the login code (a one-time-code field for digits), the delivery (after a new code: that it may come another way), the
 *   last two digits of the number it was asked for, the validity, the warning against forwarding it, a new code after the server's
 *   countdown, never again once Telegram said it has no further way to deliver one (then, for a code in the app, that no SMS comes
 *   and the code is only in the chat "Telegram"), and "Nummer ändern", which cancels the waiting sign-in like a restart and goes back
 *   to the number (for a new account through the entry, with a line that the api_hash is needed again);
 * - password: only when Telegram asks for the two-step password (a hidden field);
 * - done: the name, no AI, the device under Devices, the preview, and for a new account the first-pass rule;
 * - stopped: an unclear or final outcome, with only "Neu beginnen" and "Schliessen".
 *
 * A new sign-in of an existing account starts at the phone number; for a renewal, done also says whether the replaced session
 * was ended at Telegram.
 *
 * Nothing malformed is sent (the checks of telegram-sign-in-input.helper). The code and the password fields are emptied before
 * their request leaves. The api_hash is emptied once the sign-in got past the start (a code was sent, or the start ended in an
 * outcome, also the local clock problem, after which a new account returns to the entry). Every secret field is emptied on
 * close and on destroy.
 * Every answer is shown through TelegramSignInService (the table of the 1g2 plan): its status in a live region, its sentence in
 * an alert region, the Devices hint where a session may remain. A restart goes back to the phone number, or to the entry when
 * the api_hash is needed again.
 *
 * Closing (also Esc) while a request is open waits for its answer: a code that was just accepted may have created the account.
 * Then it closes with the result, or cancels the waiting sign-in and is dismissed. When the session ends (401) it closes by
 * itself. When the page behind it ends it closes like a click on Cancel. On every step change the focus moves to the heading or
 * to the field of the new step; when a problem appears and no request is open (a refusal that keeps the screen), it moves to the
 * first field of the shown screen, because the field was disabled while the request ran. A field whose error is shown (a check of
 * the browser or a refusal that is about that field) carries aria-invalid and the invalid style. "Weiter" and "Zurück" name the step they were shown for, so a second click before the new step
 * is shown does not move again. Open it with openGuardedDialog, the page's injector, a static backdrop, dismissWhenOwnerEnds
 * false and canLeave = allowDismiss(), then configure() it.
 * @param request - New account, or renewal with the account id and the shown name; set by configure()
 * @param formStep - The screen shown while no sign-in waits (intro, access, entry, phone)
 * @param understood - The tick on the first screen
 * @param apiId - The typed api_id
 * @param apiHash - The typed api_hash; emptied once the sign-in got past the start
 * @param displayName - The typed name in Distill; empty = "Telegram"
 * @param phone - The typed phone number
 * @param code - The typed code; emptied before it is sent
 * @param password - The typed two-step password; emptied before it is sent
 * @param localErrorKey - i18n key of a problem found before sending; null when there is none
 * @param closing - True when closing was asked while a request was open
 * @param numberChanging - True after "Nummer ändern" until the next code is asked for
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
  untracked,
} from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { TelegramReturnStep } from '../../../../application/telegram/telegram-return-step.type';
import { TelegramSignInService } from '../../../../application/telegram/telegram-sign-in.service';
import { TELEGRAM_CLOCK_KEY } from '../../../../application/telegram/telegram-text-keys.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { TelegramConstants } from '../../../../domain/constants/telegram.constants';
import { formatDuration } from '../../../../domain/helpers/duration-format.helper';
import { phoneEnding } from '../../../../domain/helpers/phone-ending.helper';
import {
  normalizedTelegramCode,
  normalizedTelegramPhone,
  TELEGRAM_API_HASH_INVALID_KEY,
  TELEGRAM_API_ID_INVALID_KEY,
  TELEGRAM_PASSWORD_EMPTY_KEY,
  telegramApiHashErrorKey,
  telegramApiIdErrorKey,
  telegramPasswordErrorKey,
} from '../../../../domain/helpers/telegram-sign-in-input.helper';
import { TelegramRefusalKind } from '../../../../domain/models/telegram/telegram-refusal-kind.type';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { TimeOfDayPipe } from '../../../shared/pipes/time-of-day.pipe';
import { TelegramDialogStep } from './telegram-dialog-step.type';
import { TelegramSignInDialogRequest } from './telegram-sign-in-dialog-request.type';
import { TelegramSignInDialogResult } from './telegram-sign-in-dialog-result.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

type BusyAction = 'request' | 'code' | 'resend' | 'password';

const FORM_STEPS: readonly TelegramDialogStep[] = ['intro', 'access', 'entry', 'phone'];
const HEADING_ID = 'telegram-sign-in-step-heading';
const STEP_FOCUS_IDS: Readonly<Partial<Record<TelegramDialogStep, string>>> = {
  intro: HEADING_ID,
  access: HEADING_ID,
  entry: 'telegram-sign-in-api-id',
  phone: 'telegram-sign-in-phone',
  code: 'telegram-sign-in-code',
  password: 'telegram-sign-in-password',
  done: 'telegram-sign-in-finish',
  stopped: HEADING_ID,
};
const BUSY_KEYS: Readonly<Record<BusyAction, string>> = {
  request: 'telegram-sign-in.phone.requesting',
  code: 'telegram-sign-in.code.checking',
  resend: 'telegram-sign-in.code.resending',
  password: 'telegram-sign-in.password.checking',
};
const DELIVERY_KEYS: Readonly<Record<string, string>> = {
  [TelegramConstants.CODE_DELIVERY_APP]: 'telegram-sign-in.code.delivery-app',
  [TelegramConstants.CODE_DELIVERY_SMS]: 'telegram-sign-in.code.delivery-sms',
};
const OTHER_DELIVERY_KEY = 'telegram-sign-in.code.delivery-other';
const RESENT_DELIVERY_KEY = 'telegram-sign-in.code.delivery-resent';
const CLOSING_KEY = 'telegram-sign-in.closing';
const RESEND_READY_KEY = 'telegram-sign-in.code.resend-ready';
const RESENT_KEY = 'telegram-sign-in.code.resent';
const PHONE_INVALID_KEY = 'telegram-sign-in.phone.invalid';
const CODE_INVALID_FORMAT_KEY = 'telegram-sign-in.code.invalid-format';
const NO_WAIT = '';
const ENTRY_STEP: TelegramDialogStep = 'entry';
const PHONE_STEP: TelegramDialogStep = 'phone';
const PHONE_RETURN: TelegramReturnStep = 'phone';
const NO_FURTHER_DELIVERY_IN_APP_KEY = 'telegram-sign-in.error.no-further-delivery-app';

@Component({
  selector: 'app-telegram-sign-in-dialog',
  imports: [TranslateModule, PasswordInputComponent, TimeOfDayPipe, ExplanationComponent],
  providers: [TelegramSignInService],
  templateUrl: './telegram-sign-in-dialog.component.html',
  styleUrl: './telegram-sign-in-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TelegramSignInDialogComponent {
  readonly signIn = inject(TelegramSignInService);
  readonly language = inject(LanguageService).language;
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private left = false;

  readonly myTelegramUrl = TelegramConstants.MY_TELEGRAM_URL;
  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly apiIdMaxLength = TelegramConstants.API_ID_INPUT_MAX_LENGTH;
  readonly apiHashMaxLength = TelegramConstants.API_HASH_INPUT_MAX_LENGTH;
  readonly phoneMaxLength = TelegramConstants.PHONE_INPUT_MAX_LENGTH;
  readonly codeMaxLength = TelegramConstants.CODE_INPUT_MAX_LENGTH;
  readonly passwordMaxLength = TelegramConstants.PASSWORD_MAX_LENGTH;

  readonly request = signal<TelegramSignInDialogRequest | null>(null);
  readonly formStep = signal<TelegramDialogStep>('intro');
  readonly understood = signal(false);
  readonly apiId = signal('');
  readonly apiHash = signal('');
  readonly displayName = signal('');
  readonly phone = signal('');
  readonly code = signal('');
  readonly password = signal('');
  readonly localErrorKey = signal<string | null>(null);
  readonly closing = signal(false);
  readonly numberChanging = signal(false);
  private readonly action = signal<BusyAction>('request');

  readonly busy = this.signIn.requestOpen;
  readonly renewing = computed(() => this.request()?.mode === 'renew');
  readonly renewName = computed(() => {
    const request = this.request();
    return request?.mode === 'renew' ? request.displayName : '';
  });
  readonly step = computed<TelegramDialogStep>(() => {
    switch (this.signIn.phase()) {
      case 'code':
        return 'code';
      case 'password':
        return 'password';
      case 'done':
        return 'done';
      case 'unclear':
      case 'final':
        return 'stopped';
      default:
        return this.formStep();
    }
  });
  private readonly codeResent = signal(false);
  readonly deliveryKey = computed(() => {
    if (this.codeResent()) return RESENT_DELIVERY_KEY;
    const delivery = this.signIn.started()?.codeDelivery ?? '';
    return Object.hasOwn(DELIVERY_KEYS, delivery) ? DELIVERY_KEYS[delivery] : OTHER_DELIVERY_KEY;
  });
  readonly phoneEnding = computed(() => phoneEnding(this.phone(), TelegramConstants.SHOWN_PHONE_DIGITS));
  readonly problemKey = computed(() => {
    const problem = this.signIn.problem();
    const inApp = this.signIn.started()?.codeDelivery === TelegramConstants.CODE_DELIVERY_APP;
    return problem?.refusal === 'NoFurtherDelivery' && inApp ? NO_FURTHER_DELIVERY_IN_APP_KEY : (problem?.key ?? null);
  });
  readonly resendWait = computed(() => formatDuration(this.signIn.resendSeconds(), this.language()));
  readonly resendOff = computed(() => this.busy() || this.signIn.resendSeconds() > 0 || this.signIn.noFurtherDelivery());
  readonly statusKey = computed(() => {
    if (this.closing()) return CLOSING_KEY;
    if (this.signIn.requestOpen()) return BUSY_KEYS[this.action()];
    if (this.step() !== 'code') return null;
    if (this.signIn.resent()) return RESENT_KEY;
    return this.signIn.resendSeconds() === 0 && !this.signIn.noFurtherDelivery() ? RESEND_READY_KEY : null;
  });
  readonly problemParams = computed(() => {
    const seconds = this.signIn.problem()?.retryAfterSeconds ?? null;
    return { wait: seconds === null ? NO_WAIT : formatDuration(seconds, this.language()) };
  });
  readonly canRestart = computed(() => this.signIn.phase() === 'unclear');
  readonly apiIdInvalid = computed(() => this.errorShownFor([TELEGRAM_API_ID_INVALID_KEY], ['ApiCredentialsInvalid', 'ApiIdPublished']));
  readonly apiHashInvalid = computed(() => this.errorShownFor([TELEGRAM_API_HASH_INVALID_KEY], ['ApiCredentialsInvalid']));
  readonly phoneInvalid = computed(() => this.errorShownFor([PHONE_INVALID_KEY], ['PhoneNumberInvalid']));
  readonly codeInvalid = computed(() => this.errorShownFor([CODE_INVALID_FORMAT_KEY], ['CodeInvalid']));
  readonly passwordInvalid = computed(() => this.errorShownFor([TELEGRAM_PASSWORD_EMPTY_KEY], ['PasswordInvalid']));

  constructor() {
    effect(() => {
      const sessionEnded = this.signIn.phase() === 'session-ended';
      const closeNow = this.closing() && !this.signIn.requestOpen();
      if (sessionEnded || closeNow) untracked(() => this.leave());
    });
    effect(() => {
      if (this.page.gone()) untracked(() => this.close());
    });
    effect(() => {
      const problem = this.signIn.problem();
      if (problem?.effect !== 'restart') return;
      untracked(() => {
        if (problem.key === TELEGRAM_CLOCK_KEY) this.apiHash.set('');
        this.formStep.set(this.restartStep(problem.returnTo));
      });
    });
    effect(() => {
      if (this.signIn.phase() !== 'ready') untracked(() => this.apiHash.set(''));
    });
    effect(() => {
      if (this.signIn.resent()) untracked(() => this.codeResent.set(true));
      if (this.signIn.started() === null) untracked(() => this.codeResent.set(false));
    });
    inject(DestroyRef).onDestroy(() => this.clearSecrets());
    this.focusEachNewStep();
  }

  configure(request: TelegramSignInDialogRequest): void {
    this.request.set(request);
    this.formStep.set(request.mode === 'renew' ? PHONE_STEP : 'intro');
  }

  next(from: TelegramDialogStep): void {
    if (from !== this.step() || this.busy()) return;
    this.localErrorKey.set(null);
    this.signIn.clearProblem();
    if (from === 'intro' && !this.understood()) return;
    if (from === ENTRY_STEP) {
      const problem = telegramApiIdErrorKey(this.apiId()) ?? telegramApiHashErrorKey(this.apiHash());
      this.localErrorKey.set(problem);
      if (problem !== null) return;
    }
    const index = FORM_STEPS.indexOf(from);
    if (index >= 0 && index < FORM_STEPS.length - 1) this.formStep.set(FORM_STEPS[index + 1]);
  }

  back(from: TelegramDialogStep): void {
    if (from !== this.step() || this.busy() || (this.renewing() && from === PHONE_STEP)) return;
    this.localErrorKey.set(null);
    this.signIn.clearProblem();
    const index = FORM_STEPS.indexOf(from);
    if (index > 0) this.formStep.set(FORM_STEPS[index - 1]);
  }

  submitEntry(event: Event): void {
    event.preventDefault();
    this.next(ENTRY_STEP);
  }

  requestCode(event: Event): void {
    event.preventDefault();
    const request = this.request();
    if (this.busy() || request === null || this.step() !== PHONE_STEP) return;
    const phoneNumber = normalizedTelegramPhone(this.phone());
    this.localErrorKey.set(phoneNumber === null ? PHONE_INVALID_KEY : null);
    if (phoneNumber === null) return;
    this.action.set('request');
    this.numberChanging.set(false);
    if (request.mode === 'renew') {
      this.signIn.requestCode({ mode: 'renew', accountId: request.accountId, body: { phoneNumber } });
      return;
    }
    const credentialsProblem = telegramApiIdErrorKey(this.apiId()) ?? telegramApiHashErrorKey(this.apiHash());
    if (credentialsProblem !== null) {
      this.localErrorKey.set(credentialsProblem);
      this.formStep.set(ENTRY_STEP);
      return;
    }
    this.signIn.requestCode({
      mode: 'new',
      body: { displayName: this.displayName().trim(), apiId: this.apiId().trim(), apiHash: this.apiHash().trim(), phoneNumber },
    });
  }

  submitCode(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.step() !== 'code') return;
    const typed = this.code();
    this.code.set('');
    const code = normalizedTelegramCode(typed);
    this.localErrorKey.set(code === null ? CODE_INVALID_FORMAT_KEY : null);
    if (code === null) return;
    this.action.set('code');
    this.signIn.submitCode(code);
  }

  resend(): void {
    if (this.resendOff()) return;
    this.localErrorKey.set(null);
    this.action.set('resend');
    this.signIn.resendCode();
  }

  submitPassword(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.step() !== 'password') return;
    const typed = this.password();
    this.password.set('');
    const problem = telegramPasswordErrorKey(typed);
    this.localErrorKey.set(problem);
    if (problem !== null) return;
    this.action.set('password');
    this.signIn.submitPassword(typed);
  }

  restart(): void {
    if (this.busy()) return;
    this.signIn.restart();
    this.localErrorKey.set(null);
    this.code.set('');
    this.password.set('');
    this.formStep.set(this.restartStep(PHONE_RETURN));
  }

  changeNumber(): void {
    if (this.busy() || this.step() !== 'code') return;
    this.restart();
    this.numberChanging.set(true);
  }

  allowDismiss(): boolean {
    if (this.signIn.completed() !== null) {
      this.leave();
      return false;
    }
    if (this.signIn.requestOpen()) {
      this.closing.set(true);
      return false;
    }
    this.clearSecrets();
    this.signIn.abandon();
    return true;
  }

  close(): void {
    if (this.signIn.requestOpen() && this.signIn.completed() === null) {
      this.closing.set(true);
      return;
    }
    this.leave();
  }

  finish(): void {
    this.leave();
  }

  private errorShownFor(localKeys: readonly string[], refusals: readonly TelegramRefusalKind[]): boolean {
    const local = this.localErrorKey();
    if (local !== null && localKeys.includes(local)) return true;
    const refusal = this.signIn.problem()?.refusal ?? null;
    return refusal !== null && refusals.includes(refusal);
  }

  private restartStep(returnTo: TelegramReturnStep): TelegramDialogStep {
    if (this.renewing()) return PHONE_STEP;
    return returnTo === ENTRY_STEP || this.apiHash() === '' ? ENTRY_STEP : PHONE_STEP;
  }

  private clearSecrets(): void {
    this.apiHash.set('');
    this.phone.set('');
    this.code.set('');
    this.password.set('');
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    this.clearSecrets();
    const completed = this.signIn.completed();
    if (completed === null) this.signIn.abandon();
    this.signIn.stop();
    if (completed === null) {
      this.activeModal.dismiss();
      return;
    }
    const result: TelegramSignInDialogResult = { accountId: completed.accountId, renewed: completed.renewed, displayName: completed.displayName };
    this.activeModal.close(result);
  }

  private focusEachNewStep(): void {
    const hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const injector = inject(Injector);
    const focusStep = (step: TelegramDialogStep): void => {
      const id = STEP_FOCUS_IDS[step];
      if (id === undefined) return;
      afterNextRender(() => hostElement.querySelector<HTMLElement>(`#${id}`)?.focus(), { injector });
    };
    let firstStep = true;
    effect(() => {
      const step = this.step();
      if (firstStep) {
        firstStep = false;
        return;
      }
      focusStep(step);
    });
    effect(() => {
      if (this.signIn.problem() === null || this.signIn.requestOpen()) return;
      focusStep(untracked(() => this.step()));
    });
  }
}
