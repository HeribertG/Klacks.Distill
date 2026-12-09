// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { ChannelGuideView } from '../../domain/models/channel-setup/channel-guide-view.type';
import { ChannelSetupOverview } from '../../domain/models/channel-setup/channel-setup-overview.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';
import { DataSetupPlaybookService } from '../../infrastructure/api/data-setup-playbook.service';
import { setupPlaybookRunOf } from '../../testing/setup-playbook.testing';
import { AssistantTurnService } from '../assistant/assistant-turn.service';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { LanguageService } from '../preferences/language.service';
import { SetupPlaybookRunService } from './setup-playbook-run.service';

const RUN = setupPlaybookRunOf();
const SECOND_STEP = 2;
const WITH_AI = { aiReady: true } as ChannelSetupOverview;
const WITHOUT_AI = { aiReady: false } as ChannelSetupOverview;
const handedOver = (serial: number, pending = true, reason = 'Loop'): SetupPlaybookRun =>
  setupPlaybookRunOf({ fallback: { reason, serial, pending } });

describe('SetupPlaybookRunService', () => {
  let service: SetupPlaybookRunService;
  let guide: {
    view: ReturnType<typeof signal<ChannelGuideView>>;
    current: ReturnType<typeof signal<SourceKind | null>>;
    overview: ReturnType<typeof signal<ChannelSetupOverview | null>>;
  };
  let turns: { askSetupHelp: ReturnType<typeof vi.fn<() => Promise<boolean>>>; running: ReturnType<typeof signal<boolean>> };
  let language: ReturnType<typeof signal<UiLanguage>>;
  let api: {
    start: ReturnType<typeof vi.fn<(kind: SourceKind, language: string) => Observable<SetupPlaybookRun>>>;
    run: ReturnType<typeof vi.fn<(language: string) => Observable<SetupPlaybookRun | null>>>;
    end: ReturnType<typeof vi.fn<() => Observable<void>>>;
    pick: ReturnType<typeof vi.fn<(key: string) => Observable<void>>>;
  };

  const arriveAt = (kind: SourceKind): void => {
    guide.view.set('channel');
    guide.current.set(kind);
    TestBed.tick();
  };

  beforeEach(() => {
    guide = {
      view: signal<ChannelGuideView>('closed'),
      current: signal<SourceKind | null>(null),
      overview: signal<ChannelSetupOverview | null>(WITH_AI),
    };
    turns = { askSetupHelp: vi.fn(() => Promise.resolve(true)), running: signal(false) };
    language = signal<UiLanguage>('de');
    api = {
      start: vi.fn(() => of(RUN)),
      run: vi.fn(() => of<SetupPlaybookRun | null>(RUN)),
      end: vi.fn(() => of(undefined)),
      pick: vi.fn(() => of(undefined)),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: ChannelSetupGuideService, useValue: guide },
        { provide: DataSetupPlaybookService, useValue: api },
        { provide: LanguageService, useValue: { language } },
        { provide: AssistantTurnService, useValue: turns },
      ],
    });
    service = TestBed.inject(SetupPlaybookRunService);
    TestBed.tick();
  });

  it('has no run and asks the server nothing while the guide stands at no kind', () => {
    expect(service.run()).toBeNull();
    expect(api.start).not.toHaveBeenCalled();
    expect(api.end).not.toHaveBeenCalled();
  });

  it('starts a run when the guide arrives at a kind', () => {
    arriveAt('Imap');

    expect(api.start).toHaveBeenCalledWith('Imap', 'de');
    expect(service.run()).toEqual(RUN);
  });

  it('does not start a run for a kind the guide knows while its bubble shows something else', () => {
    guide.view.set('selection');
    guide.current.set('Imap');
    TestBed.tick();

    expect(api.start).not.toHaveBeenCalled();
  });

  it('ends the run when the guide leaves the kind', () => {
    arriveAt('Imap');

    guide.view.set('selection');
    TestBed.tick();

    expect(api.end).toHaveBeenCalledTimes(1);
    expect(service.run()).toBeNull();
  });

  it('starts a new run when the guide moves to another kind, without ending in between', () => {
    arriveAt('Imap');

    guide.current.set('Slack');
    TestBed.tick();

    expect(api.start).toHaveBeenLastCalledWith('Slack', 'de');
    expect(api.end).not.toHaveBeenCalled();
  });

  it('does not start twice for the same kind', () => {
    arriveAt('Imap');

    guide.view.set('channel');
    TestBed.tick();

    expect(api.start).toHaveBeenCalledTimes(1);
  });

  it('ignores the answer of a start the guide already left', () => {
    const late = new Subject<SetupPlaybookRun>();
    api.start.mockReturnValueOnce(late);
    arriveAt('Imap');

    guide.view.set('closed');
    TestBed.tick();
    late.next(RUN);

    expect(service.run()).toBeNull();
  });

  it('shows no run when the start fails', () => {
    api.start.mockReturnValueOnce(throwError(() => new Error('offline')));

    arriveAt('Imap');

    expect(service.run()).toBeNull();
  });

  it('refreshes only while a run is active', () => {
    service.refresh();
    expect(api.run).not.toHaveBeenCalled();

    arriveAt('Imap');
    api.run.mockReturnValue(of(setupPlaybookRunOf({ stepNumber: SECOND_STEP })));
    service.refresh();

    expect(api.run).toHaveBeenCalledWith('de');
    expect(service.run()?.stepNumber).toBe(SECOND_STEP);
  });

  it('ignores the answer of a refresh the guide already left', () => {
    const late = new Subject<SetupPlaybookRun | null>();
    arriveAt('Imap');
    api.run.mockReturnValueOnce(late);
    service.refresh();

    guide.view.set('closed');
    TestBed.tick();
    late.next(RUN);

    expect(service.run()).toBeNull();
  });

  it('keeps the shown run when a refresh fails and drops it when the server has none', () => {
    arriveAt('Imap');

    api.run.mockReturnValue(throwError(() => new Error('offline')));
    service.refresh();
    expect(service.run()).toEqual(RUN);

    api.run.mockReturnValue(of(null));
    service.refresh();
    expect(service.run()).toBeNull();
  });

  it('shows no run of the old kind while the start for the next kind is open', () => {
    arriveAt('Imap');
    api.start.mockReturnValueOnce(new Subject<SetupPlaybookRun>());

    guide.current.set('Slack');
    TestBed.tick();

    expect(service.run()).toBeNull();
  });

  it('does not show a run of another kind that a refresh answers', () => {
    arriveAt('Imap');
    api.run.mockReturnValue(of(setupPlaybookRunOf({ kind: 'Slack', playbookKey: 'slack' })));

    service.refresh();

    expect(service.run()).toBeNull();
  });

  it('starts again at the next refresh when no run is shown, instead of reading', () => {
    api.start.mockReturnValueOnce(throwError(() => new Error('offline')));
    arriveAt('Imap');
    expect(service.run()).toBeNull();

    service.refresh();

    expect(api.start).toHaveBeenCalledTimes(2);
    expect(api.run).not.toHaveBeenCalled();
    expect(service.run()).toEqual(RUN);
  });

  it('starts again after the server lost the run', () => {
    arriveAt('Imap');
    api.run.mockReturnValue(of(null));
    service.refresh();
    expect(service.run()).toBeNull();

    service.refresh();

    expect(api.start).toHaveBeenCalledTimes(2);
    expect(service.run()).toEqual(RUN);
  });

  it('does not start a second time while a start is open', () => {
    api.start.mockReturnValueOnce(new Subject<SetupPlaybookRun>());
    arriveAt('Imap');

    service.refresh();

    expect(api.start).toHaveBeenCalledTimes(1);
    expect(api.run).not.toHaveBeenCalled();
  });

  it('reads the run once after the start answered when a refresh was asked for meanwhile', () => {
    const opening = new Subject<SetupPlaybookRun>();
    api.start.mockReturnValueOnce(opening);
    arriveAt('Imap');
    const moved = setupPlaybookRunOf({ kind: 'Imap', stepNumber: 2 });
    api.run.mockReturnValue(of(moved));

    service.refresh();
    service.refresh();
    opening.next(RUN);

    expect(api.run).toHaveBeenCalledTimes(1);
    expect(service.run()).toEqual(moved);
  });

  it('starts once and reads nothing when it is created while the guide stands at a kind', () => {
    TestBed.resetTestingModule();
    guide.view.set('channel');
    guide.current.set('Imap');
    TestBed.configureTestingModule({
      providers: [
        { provide: ChannelSetupGuideService, useValue: guide },
        { provide: DataSetupPlaybookService, useValue: api },
        { provide: LanguageService, useValue: { language } },
        { provide: AssistantTurnService, useValue: turns },
      ],
    });

    service = TestBed.inject(SetupPlaybookRunService);
    TestBed.tick();

    expect(api.start).toHaveBeenCalledTimes(1);
    expect(api.run).not.toHaveBeenCalled();
    expect(service.run()).toEqual(RUN);
  });

  it('reads the run again in the new language when the owner switches the language', () => {
    arriveAt('Imap');
    expect(api.run).not.toHaveBeenCalled();

    language.set('fr');
    TestBed.tick();

    expect(api.run).toHaveBeenCalledWith('fr');
  });

  it('picks a provider and reads the run again', () => {
    arriveAt('Imap');
    api.run.mockReturnValue(of(setupPlaybookRunOf({ playbookKey: 'mail-hostpoint' })));

    service.pick('mail-hostpoint');

    expect(api.pick).toHaveBeenCalledWith('mail-hostpoint');
    expect(service.run()?.playbookKey).toBe('mail-hostpoint');
  });

  it('picks nothing without a run and keeps the run when the pick fails', () => {
    service.pick('mail-hostpoint');
    expect(api.pick).not.toHaveBeenCalled();

    arriveAt('Imap');
    api.pick.mockReturnValue(throwError(() => new Error('refused')));
    service.pick('mail-hostpoint');

    expect(service.run()).toEqual(RUN);
    expect(api.run).not.toHaveBeenCalled();
  });

  describe('the handover to the assistant', () => {
    const readRun = async (run: SetupPlaybookRun): Promise<void> => {
      api.run.mockImplementation(() => of({ ...run }));
      service.refresh();
      TestBed.tick();
      await Promise.resolve();
      TestBed.tick();
    };

    it('asks nothing while the run handed nothing over', async () => {
      arriveAt('Imap');

      await readRun(setupPlaybookRunOf());

      expect(service.aiReady()).toBe(true);
      expect(turns.askSetupHelp).not.toHaveBeenCalled();
    });

    it('asks the assistant once for a pending fallback when the AI is ready, and reads the run again when the turn ended', async () => {
      arriveAt('Imap');

      await readRun(handedOver(1));
      const readsAfterTheTurn = api.run.mock.calls.length;
      await readRun(handedOver(1));

      expect(turns.askSetupHelp).toHaveBeenCalledTimes(1);
      expect(readsAfterTheTurn).toBe(2);
    });

    it('asks again for a new trigger', async () => {
      arriveAt('Imap');

      await readRun(handedOver(1));
      await readRun(handedOver(2, true, 'UnknownProvider'));

      expect(turns.askSetupHelp).toHaveBeenCalledTimes(2);
    });

    it('does not ask without an AI key, asks once the AI is ready, and not for a fallback that was taken', async () => {
      guide.overview.set(WITHOUT_AI);
      arriveAt('Imap');

      await readRun(handedOver(1));
      expect(service.aiReady()).toBe(false);
      expect(turns.askSetupHelp).not.toHaveBeenCalled();

      guide.overview.set(WITH_AI);
      TestBed.tick();
      await Promise.resolve();
      expect(turns.askSetupHelp).toHaveBeenCalledTimes(1);

      await readRun(handedOver(2, false));
      expect(turns.askSetupHelp).toHaveBeenCalledTimes(1);
    });

    it('does not ask while the overview of the guide is not loaded', async () => {
      guide.overview.set(null);
      arriveAt('Imap');

      await readRun(handedOver(1));

      expect(turns.askSetupHelp).not.toHaveBeenCalled();
    });

    it('waits while another turn runs and asks when it ended', async () => {
      turns.running.set(true);
      arriveAt('Imap');

      await readRun(handedOver(1));
      expect(turns.askSetupHelp).not.toHaveBeenCalled();

      turns.running.set(false);
      TestBed.tick();
      await Promise.resolve();

      expect(turns.askSetupHelp).toHaveBeenCalledTimes(1);
    });

    it('does not read the run in a circle when the question could not be sent, and asks again at the next change', async () => {
      turns.askSetupHelp.mockResolvedValueOnce(false);
      arriveAt('Imap');

      await readRun(handedOver(1));
      expect(turns.askSetupHelp).toHaveBeenCalledTimes(1);
      expect(api.run).toHaveBeenCalledTimes(1);

      await readRun(handedOver(1));
      expect(turns.askSetupHelp).toHaveBeenCalledTimes(2);
    });

    it('asks again for the first handover of a new run', async () => {
      arriveAt('Imap');
      await readRun(handedOver(1));

      guide.current.set('Slack');
      TestBed.tick();
      await readRun(setupPlaybookRunOf({ kind: 'Slack', fallback: { reason: 'MissingExplanation', serial: 1, pending: true } }));

      expect(turns.askSetupHelp).toHaveBeenCalledTimes(2);
    });
  });
});
