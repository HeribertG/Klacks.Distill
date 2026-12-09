// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { SignInHaltReleaseService } from '../../../../application/mailboxes/sign-in-halt-release.service';
import { SetupPlaybookRunService } from '../../../../application/setup-playbook/setup-playbook-run.service';
import { SetupPlaybookRun } from '../../../../domain/models/setup-playbook/setup-playbook-run.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { setupPlaybookRunOf } from '../../../../testing/setup-playbook.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SetupPlaybookPanelComponent } from './setup-playbook-panel.component';

const RUN = setupPlaybookRunOf({
  playbookKey: 'mail-gmail',
  name: 'Gmail',
  prepare: ['Your mail address', 'An app password'],
  step: { id: 'sign-in', title: 'Enter the password', text: 'Enter the app password.', why: 'The provider refuses the normal password.' },
  nextTitle: 'Check the connection',
  stepNumber: 2,
  stepCount: 3,
});

describe('SetupPlaybookPanelComponent', () => {
  let fixture: ComponentFixture<SetupPlaybookPanelComponent>;
  let host: HTMLElement;
  let run: WritableSignal<SetupPlaybookRun | null>;
  let pick: ReturnType<typeof vi.fn>;
  let aiReady: WritableSignal<boolean>;
  let release: ReturnType<typeof vi.fn>;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SetupPlaybookPanelComponent],
      providers: [
        englishTranslation(),
        { provide: SetupPlaybookRunService, useValue: { run, pick, aiReady } },
        { provide: SignInHaltReleaseService, useValue: { release } },
      ],
    });
    useEnglish();
    fixture = TestBed.createComponent(SetupPlaybookPanelComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const part = (testId: string): HTMLElement | null => host.querySelector(`[data-testid="${testId}"]`);
  const text = (testId: string): string => textOf(part(testId));
  const texts = (testId: string): string[] => Array.from(host.querySelectorAll(`[data-testid="${testId}"]`)).map(textOf);

  beforeEach(() => {
    run = signal<SetupPlaybookRun | null>(null);
    pick = vi.fn();
    aiReady = signal(true);
    release = vi.fn(() => of(undefined));
  });

  afterEach(() => TestBed.resetTestingModule());

  it('renders nothing without a run', async () => {
    await create();

    expect(part('setup-playbook')).toBeNull();
  });

  it('shows the step count as a label above its own thin bar, never on the grey Bootstrap .progress', async () => {
    run.set(RUN);
    await create();

    const label = part('setup-playbook-progress') as HTMLElement;
    const bar = part('setup-playbook-progress-bar') as HTMLProgressElement;
    expect(label.classList.contains('progress')).toBe(false);
    expect(label.closest('.progress')).toBeNull();
    expect(bar.tagName).toBe('PROGRESS');
    expect(bar.value).toBe(2);
    expect(bar.max).toBe(3);
    expect(bar.getAttribute('aria-labelledby')).toBe(label.id);
    expect(label.compareDocumentPosition(bar)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
  });

  it('shows what to have ready, the step, the reason and what comes next', async () => {
    run.set(RUN);
    await create();

    expect(part('setup-playbook')?.getAttribute('aria-label')).toBe('Gmail');
    expect(text('setup-playbook-prepare-heading')).toBe('Have ready');
    expect(texts('setup-playbook-prepare-line')).toEqual(['Your mail address', 'An app password']);
    expect(text('setup-playbook-progress')).toBe('Step 2 of 3');
    expect(text('setup-playbook-step-title')).toBe('Enter the password');
    expect(text('setup-playbook-step-text')).toBe('Enter the app password.');
    expect(text('setup-playbook-step-why')).toBe('Why The provider refuses the normal password.');
    expect(text('setup-playbook-next')).toBe('After that Check the connection');
    expect(part('setup-playbook-done')).toBeNull();
    expect(part('setup-playbook-details')).toBeNull();
  });

  it('shows no heading for what to have ready when there is nothing to have ready', async () => {
    run.set({ ...RUN, prepare: [] });
    await create();

    expect(part('setup-playbook-prepare-heading')).toBeNull();
    expect(text('setup-playbook-step-title')).toBe('Enter the password');
  });

  it('shows no next line on the last step', async () => {
    run.set({ ...RUN, nextTitle: null });
    await create();

    expect(part('setup-playbook-next')).toBeNull();
  });

  it('says that the channel is connected when the run is finished', async () => {
    run.set({ ...RUN, step: null, nextTitle: null, finished: true });
    await create();

    expect(text('setup-playbook-done')).toBe('Done. This channel is connected.');
    expect(part('setup-playbook-step-title')).toBeNull();
    expect(part('setup-playbook-progress')).toBeNull();
  });

  it('follows the run when the server moves it on', async () => {
    run.set(RUN);
    await create();

    run.set({ ...RUN, step: { id: 'check', title: 'Check the connection', text: 'Distill tests it.', why: 'So you see it works.' }, nextTitle: null, stepNumber: 3 });
    await settle(fixture);

    expect(text('setup-playbook-progress')).toBe('Step 3 of 3');
    expect(text('setup-playbook-step-title')).toBe('Check the connection');
  });

  it('offers the picks with the provider name and picks one', async () => {
    run.set({ ...RUN, picks: [{ key: 'mail-hostpoint', name: 'Hostpoint' }] });
    await create();

    const button = part('setup-playbook-pick') as HTMLButtonElement;
    expect(textOf(button)).toBe('My mailbox is at Hostpoint');
    expect(button.type).toBe('button');
    button.click();

    expect(pick).toHaveBeenCalledWith('mail-hostpoint');
  });

  it('shows the error only under details, closed at first', async () => {
    run.set({ ...RUN, failure: { error: 'SourceConnectionTestKind.Failed', count: 2, explain: null, next: null, explainKey: null } });
    await create();

    const details = part('setup-playbook-details') as HTMLDetailsElement;
    expect(details.open).toBe(false);
    expect(textOf(details.querySelector('summary'))).toBe('Details');
    expect(textOf(details.querySelector('p'))).toBe('Error code SourceConnectionTestKind.Failed, 2 time(s) in this step');
    const outside = (part('setup-playbook') as HTMLElement).cloneNode(true) as HTMLElement;
    outside.querySelector('[data-testid="setup-playbook-details"]')?.remove();
    expect(outside.textContent).not.toContain('SourceConnectionTestKind');
  });

  it('explains a failure with the text of the playbook and says how to go on', async () => {
    run.set({ ...RUN, failure: { error: 'X.Y', count: 1, explain: 'Gmail rejected the sign-in.', next: 'Get an app password.', explainKey: null } });
    await create();

    expect(textOf(part('setup-playbook-problem')?.querySelector('.heading') ?? null)).toBe('That did not work');
    expect(text('setup-playbook-explain')).toBe('Gmail rejected the sign-in.');
    expect(text('setup-playbook-what-now')).toBe('What to do next Get an app password.');
  });

  it('explains a failure with the general text key and names no next step', async () => {
    run.set({ ...RUN, failure: { error: 'X.Y', count: 1, explain: null, next: null, explainKey: 'connection-test.kind.slack-failed' } });
    await create();

    expect(text('setup-playbook-explain')).toContain('The check at Slack did not work.');
    expect(part('setup-playbook-what-now')).toBeNull();
  });

  it('never translates a key with a prefix the guide does not know and says that there is no explanation', async () => {
    run.set({ ...RUN, failure: { error: 'X.Y', count: 1, explain: null, next: null, explainKey: 'errors.unreachable' } });
    await create();

    expect(text('setup-playbook-explain')).toBe('Distill has no explanation for this yet.');
  });

  it('says so when there is no explanation yet', async () => {
    run.set({ ...RUN, failure: { error: 'X.Y', count: 1, explain: null, next: null, explainKey: null } });
    await create();

    expect(text('setup-playbook-explain')).toBe('Distill has no explanation for this yet.');
  });

  it('keeps the error code out of the explanation', async () => {
    run.set({ ...RUN, failure: { error: 'SourceConnectionTestKind.Failed', count: 1, explain: null, next: null, explainKey: 'connection-test.kind.failed' } });
    await create();

    expect(textOf(part('setup-playbook-problem'))).not.toContain('SourceConnectionTestKind');
  });

  describe('the sign-in halt and the handover', () => {
    const HALT = { error: 'SourceConnectionTestKind.SignInHalted', count: 1, explain: null, next: null, explainKey: 'connection-test.kind.sign-in-halted' };
    const releaseButton = (): HTMLButtonElement | null => host.querySelector<HTMLButtonElement>('[data-testid="sign-in-halt-release"]');

    it('shows the halt with the release while the run is halted, and releases the halted mailbox on the click', async () => {
      run.set({ ...RUN, halted: true, haltedAccountId: 'a1', failure: HALT });
      await create();

      expect(text('setup-playbook-explain')).toContain('The provider rejected the password three times.');
      expect(text('setup-playbook-explain')).toContain('wait a quarter of an hour');
      expect(textOf(releaseButton())).toBe('Try once more anyway');
      expect(release).not.toHaveBeenCalled();

      releaseButton()?.click();
      await settle(fixture);

      expect(release).toHaveBeenCalledWith('a1');
      expect(text('sign-in-halt-message')).toContain('One more try is released.');
    });

    it('offers no release once the halt is released, although the last error is still the halt', async () => {
      run.set({ ...RUN, halted: false, haltedAccountId: 'a1', failure: HALT });
      await create();

      expect(releaseButton()).toBeNull();
    });

    it('offers no release for another failure', async () => {
      run.set({
        ...RUN,
        halted: true,
        haltedAccountId: 'a1',
        failure: { ...HALT, error: 'SourceConnectionTestKind.AuthenticationFailed', explainKey: 'connection-test.kind.authentication-failed' },
      });
      await create();

      expect(releaseButton()).toBeNull();
    });

    it('shows no handover line while the run handed nothing over', async () => {
      run.set(RUN);
      await create();

      expect(part('setup-playbook-fallback')).toBeNull();
    });

    it('says that the assistant takes over when the AI is ready', async () => {
      run.set({ ...RUN, fallback: { reason: 'Loop', serial: 1, pending: false } });
      await create();

      expect(text('setup-playbook-fallback')).toBe(
        'The playbook does not get further here. The assistant is looking at it; its answer is in the conversation.',
      );
    });

    it('says the same while the question to the assistant is still on its way', async () => {
      run.set({ ...RUN, fallback: { reason: 'Loop', serial: 1, pending: true } });
      await create();

      expect(text('setup-playbook-fallback')).toContain('The assistant is looking at it');
    });

    it('shows the hint to set up the AI when there is no AI key', async () => {
      aiReady.set(false);
      run.set({ ...RUN, fallback: { reason: 'Loop', serial: 1, pending: true } });
      await create();

      expect(text('setup-playbook-fallback')).toBe(
        'The playbook does not get further here. With an AI key the assistant could help you now; you set it up under Settings › AI.',
      );
    });
  });
});
