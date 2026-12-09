// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { SignInHaltReleaseService } from '../../../application/mailboxes/sign-in-halt-release.service';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { SignInHaltReleaseComponent } from './sign-in-halt-release.component';

const HALTED = 'connection-test.kind.sign-in-halted';
const REJECTED = 'connection-test.kind.authentication-failed';
const RELEASE_LABEL = 'Try once more anyway';
const RELEASED_TEXT = 'One more try is released. Enter the password again or check the connection once more.';
const ERROR_TEXT = 'That did not work. Try again.';

describe('SignInHaltReleaseComponent', () => {
  let fixture: ComponentFixture<SignInHaltReleaseComponent>;
  let host: HTMLElement;
  let halts: { release: ReturnType<typeof vi.fn<(accountId: string) => Observable<void>>> };

  const create = async (inputs: { outcomeKey: string | null; accountId: string | null }): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SignInHaltReleaseComponent],
      providers: [englishTranslation(), { provide: SignInHaltReleaseService, useValue: halts }],
    });
    useEnglish();
    fixture = TestBed.createComponent(SignInHaltReleaseComponent);
    fixture.componentRef.setInput('outcomeKey', inputs.outcomeKey);
    fixture.componentRef.setInput('accountId', inputs.accountId);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const button = (): HTMLButtonElement | null => host.querySelector<HTMLButtonElement>('[data-testid="sign-in-halt-release"]');
  const message = (): HTMLElement | null => host.querySelector<HTMLElement>('[data-testid="sign-in-halt-message"]');
  const setOutcome = async (key: string | null): Promise<void> => {
    fixture.componentRef.setInput('outcomeKey', key);
    await settle(fixture);
  };

  beforeEach(() => {
    halts = { release: vi.fn(() => of(undefined)) };
  });

  afterEach(() => TestBed.resetTestingModule());

  it('renders nothing for another outcome', async () => {
    await create({ outcomeKey: REJECTED, accountId: 'a1' });

    expect(button()).toBeNull();
    expect(message()).toBeNull();
  });

  it('renders nothing without an account', async () => {
    await create({ outcomeKey: HALTED, accountId: null });

    expect(button()).toBeNull();
  });

  it('offers the release for a halted mailbox and releases nothing by itself', async () => {
    await create({ outcomeKey: HALTED, accountId: 'a1' });

    expect(textOf(button())).toBe(RELEASE_LABEL);
    expect(halts.release).not.toHaveBeenCalled();
  });

  it('releases one more try on a deliberate click and says so', async () => {
    await create({ outcomeKey: HALTED, accountId: 'a1' });

    button()?.click();
    await settle(fixture);

    expect(halts.release).toHaveBeenCalledTimes(1);
    expect(halts.release).toHaveBeenCalledWith('a1');
    expect(textOf(message())).toBe(RELEASED_TEXT);
    expect(button()).toBeNull();
  });

  it('releases once while the release is running', async () => {
    const answer = new Subject<void>();
    halts.release.mockReturnValue(answer);
    await create({ outcomeKey: HALTED, accountId: 'a1' });

    button()?.click();
    await settle(fixture);
    expect(button()?.disabled).toBe(true);
    button()?.click();

    expect(halts.release).toHaveBeenCalledTimes(1);
  });

  it('offers the release again when the mailbox is halted a second time', async () => {
    await create({ outcomeKey: HALTED, accountId: 'a1' });
    button()?.click();
    await settle(fixture);

    await setOutcome(REJECTED);
    expect(message()).toBeNull();
    await setOutcome(HALTED);

    expect(button()?.disabled).toBe(false);
    expect(message()).toBeNull();
  });

  it('says so when the release fails and keeps the button', async () => {
    halts.release.mockReturnValue(throwError(() => new Error('offline')));
    await create({ outcomeKey: HALTED, accountId: 'a1' });

    button()?.click();
    await settle(fixture);

    expect(textOf(message())).toBe(ERROR_TEXT);
    expect(button()?.disabled).toBe(false);
  });
});
