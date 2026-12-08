// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { ChannelGuideView } from '../../domain/models/channel-setup/channel-guide-view.type';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';
import { DataSetupPlaybookService } from '../../infrastructure/api/data-setup-playbook.service';
import { setupPlaybookRunOf } from '../../testing/setup-playbook.testing';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { LanguageService } from '../preferences/language.service';
import { SetupPlaybookRunService } from './setup-playbook-run.service';

const RUN = setupPlaybookRunOf();
const SECOND_STEP = 2;

describe('SetupPlaybookRunService', () => {
  let service: SetupPlaybookRunService;
  let guide: { view: ReturnType<typeof signal<ChannelGuideView>>; current: ReturnType<typeof signal<SourceKind | null>> };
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
    guide = { view: signal<ChannelGuideView>('closed'), current: signal<SourceKind | null>(null) };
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
});
