// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { NoteFocusRequestService } from '../../../application/notes/note-focus-request.service';
import { BriefingAnswer } from '../../../domain/models/briefing/briefing-answer.interface';
import { BriefingPoint } from '../../../domain/models/briefing/briefing-point.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { BriefingBannerComponent } from './briefing-banner.component';
import { BriefingOpenCommandComponent } from './briefing-open-command.component';
import { BriefingPanelComponent } from './briefing-panel.component';

@Component({
  imports: [BriefingOpenCommandComponent, BriefingPanelComponent],
  template: `<app-briefing-open-command /><app-briefing-panel />`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class NotesHeadHostComponent {}

const pointOf = (overrides: Partial<BriefingPoint> = {}): BriefingPoint => ({
  messageRefId: 'm1',
  createdUtc: '2026-12-11T09:00:00Z',
  platform: 'Telegram',
  sourceAccountId: 'acc-1',
  accountName: 'Work',
  senderName: 'Anna',
  text: 'Anna asks for the offer by Friday.',
  fromSentence: true,
  importance: 4,
  deadline: null,
  urgent: true,
  ...overrides,
});

const answerOf = (overrides: Partial<BriefingAnswer> = {}): BriefingAnswer => ({
  offered: true,
  sinceUtc: '2026-12-11T08:00:00Z',
  untilUtc: '2026-12-11T13:00:00Z',
  newCount: 3,
  points: [pointOf(), pointOf({ messageRefId: 'm2', senderName: '', text: 'A <b>parcel</b> arrives.', urgent: false, importance: 2 })],
  pauseHours: 3,
  ...overrides,
});

describe('briefing banner and panel', () => {
  let banner: ComponentFixture<BriefingBannerComponent>;
  let panel: ComponentFixture<BriefingPanelComponent>;
  let http: HttpTestingController;
  let briefing: BriefingService;
  const spoken = signal<string | null>(null);
  const speech = {
    status: signal<{ ready: boolean } | null>({ ready: true }),
    explanationSpoken: spoken.asReadonly(),
    readExplanation: vi.fn(),
    stop: vi.fn(),
  };

  const settleAll = async (): Promise<void> => {
    await settle(banner);
    await settle(panel);
  };

  const open = async (answer: BriefingAnswer = answerOf()): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [BriefingBannerComponent, BriefingPanelComponent, NotesHeadHostComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: AssistantSpeechService, useValue: speech },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    briefing = TestBed.inject(BriefingService);
    banner = TestBed.createComponent(BriefingBannerComponent);
    panel = TestBed.createComponent(BriefingPanelComponent);
    briefing.start();
    http.expectOne('/api/briefing').flush(answer);
    await settleAll();
  };

  const bannerHost = (): HTMLElement => banner.nativeElement as HTMLElement;
  const panelHost = (): HTMLElement => panel.nativeElement as HTMLElement;
  const openPanel = async (answer: BriefingAnswer = answerOf()): Promise<void> => {
    (bannerHost().querySelector('#briefing-banner-open') as HTMLButtonElement).click();
    http.expectOne('/api/briefing').flush(answer);
    await settleAll();
  };

  beforeEach(() => {
    speech.readExplanation.mockClear();
    speech.stop.mockClear();
    speech.status.set({ ready: true });
    spoken.set(null);
  });

  afterEach(() => {
    briefing.stop();
    http.verify();
  });

  it('shows the count of new notes in the banner, with icon commands only', async () => {
    await open();

    expect(textOf(bannerHost().querySelector('#briefing-banner'))).toContain('3');
    const buttons = Array.from(bannerHost().querySelectorAll('button'));
    expect(buttons.map((button) => button.textContent?.trim())).toEqual(['', '']);
    expect(buttons.every((button) => button.getAttribute('aria-label') !== null || button.getAttribute('title') !== null)).toBe(true);
  });

  it('shows no banner when the server does not offer the briefing', async () => {
    await open(answerOf({ offered: false }));

    expect(bannerHost().querySelector('#briefing-banner')).toBeNull();
  });

  it('opens the panel with the urgent group first, "someone" for a missing sender, the text as plain text and the rest counted', async () => {
    await open();
    await openPanel();

    expect(bannerHost().querySelector('#briefing-banner')).toBeNull();
    const groups = Array.from(panelHost().querySelectorAll('.briefing-group')).map((group) => textOf(group));
    expect(groups.length).toBe(2);
    const points = Array.from(panelHost().querySelectorAll('.briefing-point'));
    expect(points.map((point) => point.getAttribute('data-briefing-note-id'))).toEqual(['m1', 'm2']);
    expect(textOf(points[1].querySelector('.briefing-sender'))).toBe('someone');
    expect(points[1].querySelector('b')).toBeNull();
    expect(textOf(points[1].querySelector('.briefing-text'))).toBe('A <b>parcel</b> arrives.');
    expect(textOf(panelHost().querySelector('#briefing-more'))).toContain('1');
  });

  it('says that nothing is new when the panel is opened without new notes', async () => {
    await open(answerOf({ offered: false, newCount: 0, points: [] }));
    briefing.openPanel();
    http.expectOne('/api/briefing').flush(answerOf({ offered: false, newCount: 0, points: [] }));
    await settleAll();

    expect(panelHost().querySelector('#briefing-nothing')).not.toBeNull();
  });

  it('marks all as seen with the end of the shown window and closes the panel', async () => {
    await open();
    await openPanel();

    (panelHost().querySelector('#briefing-seen') as HTMLButtonElement).click();
    const seen = http.expectOne({ method: 'POST', url: '/api/briefing/seen' });
    expect(seen.request.body).toEqual({ untilUtc: '2026-12-11T13:00:00Z' });
    seen.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/briefing').flush(answerOf({ offered: false, newCount: 0, points: [] }));
    await settleAll();

    expect(panelHost().querySelector('#briefing-panel')).toBeNull();
    expect(bannerHost().querySelector('#briefing-banner')).toBeNull();
  });

  it('moves the focus to the title on open and gives it back to the banner command on close', async () => {
    await open();
    document.body.appendChild(bannerHost());
    (bannerHost().querySelector('#briefing-banner-open') as HTMLButtonElement).focus();
    await openPanel();
    expect(document.activeElement?.id).toBe('briefing-panel-title');

    (panelHost().querySelector('#briefing-close') as HTMLButtonElement).click();
    await settleAll();

    expect(document.activeElement?.id).toBe('briefing-banner-open');
    bannerHost().remove();
  });

  it('names a failed first read in the panel instead of loading for ever', async () => {
    await open();
    briefing.stop();
    briefing.start();
    http.expectOne('/api/briefing').flush(null, { status: 503, statusText: 'Unavailable' });
    briefing.openPanel();
    http.expectOne('/api/briefing').flush(null, { status: 503, statusText: 'Unavailable' });
    await settleAll();

    expect(panelHost().querySelector('#briefing-read-error')).not.toBeNull();
    expect(panelHost().querySelector('.briefing-loading')).toBeNull();
  });

  it('shows a failed dismiss in the banner itself', async () => {
    await open();

    (bannerHost().querySelector('#briefing-banner-dismiss') as HTMLButtonElement).click();
    http.expectOne('/api/briefing/seen').flush(null, { status: 500, statusText: 'Error' });
    await settleAll();

    expect(bannerHost().querySelector('#briefing-banner-error')).not.toBeNull();
  });

  it('closes on Esc without marking anything as seen', async () => {
    await open();
    await openPanel();

    panelHost().querySelector('#briefing-panel')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await settleAll();

    expect(panelHost().querySelector('#briefing-panel')).toBeNull();
    http.expectNone('/api/briefing/seen');
  });

  it('reads the briefing aloud in the click itself, and not while the voice is not ready', async () => {
    await open();
    await openPanel();

    (panelHost().querySelector('#briefing-read') as HTMLButtonElement).click();
    expect(speech.readExplanation).toHaveBeenCalledTimes(1);
    const [id, text] = speech.readExplanation.mock.calls[0] as [string, string];
    expect(id).toBe('briefing');
    expect(text).toContain('Anna asks for the offer by Friday.');

    speech.status.set({ ready: false });
    await settleAll();
    (panelHost().querySelector('#briefing-read') as HTMLButtonElement).click();
    expect(speech.readExplanation).toHaveBeenCalledTimes(1);
  });

  it('opens the notes page for a point, newest first filtered by its account only, asks for its card and steps aside without "seen"', async () => {
    await open(answerOf({ points: [pointOf(), pointOf({ messageRefId: 'm2', sourceAccountId: 'acc-2', urgent: false })] }));
    await openPanel(answerOf({ points: [pointOf(), pointOf({ messageRefId: 'm2', sourceAccountId: 'acc-2', urgent: false })] }));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    (panelHost().querySelector('[data-briefing-note-id="m2"]') as HTMLButtonElement).click();
    await settleAll();

    expect(navigate).toHaveBeenCalledWith(['/', 'notes'], {
      queryParams: expect.objectContaining({ sort: 'Received', state: null, importance: null, kind: null, q: null, account: 'acc-2' }),
    });
    expect(TestBed.inject(NoteFocusRequestService).pending()).toBe('m2');
    expect(panelHost().querySelector('#briefing-panel')).toBeNull();
    expect(bannerHost().querySelector('#briefing-banner')).toBeNull();
    http.expectNone('/api/briefing/seen');
  });

  it('still asks for the card when the notes page already shows that filtered list and the router skips the navigation', async () => {
    await open();
    await openPanel(answerOf());
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(false);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/notes?account=acc-1&sort=Received');

    (panelHost().querySelector('[data-briefing-note-id="m1"]') as HTMLButtonElement).click();
    await settleAll();

    expect(TestBed.inject(NoteFocusRequestService).pending()).toBe('m1');
  });

  it('asks for no card when the navigation to the notes page was refused', async () => {
    await open();
    await openPanel(answerOf());
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(false);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/settings');

    (panelHost().querySelector('[data-briefing-note-id="m1"]') as HTMLButtonElement).click();
    await settleAll();

    expect(TestBed.inject(NoteFocusRequestService).pending()).toBeNull();
  });

  it('does not take the focus back to the opener when a point was clicked, so the requested card keeps it', async () => {
    await open();
    const opener = document.createElement('button');
    document.body.appendChild(opener);
    opener.focus();
    briefing.openPanel();
    http.expectOne('/api/briefing').flush(answerOf());
    await settleAll();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    (panelHost().querySelector('[data-briefing-note-id="m1"]') as HTMLButtonElement).click();
    await settleAll();

    expect(document.activeElement).not.toBe(opener);
    opener.remove();
  });

  it('ends every point with a hidden arrow inside its one button', async () => {
    await open();
    await openPanel();

    const points = Array.from(panelHost().querySelectorAll<HTMLButtonElement>('.briefing-point'));
    expect(points.length).toBe(2);
    for (const point of points) {
      const arrow = point.lastElementChild as HTMLElement;
      expect(arrow.classList).toContain('briefing-jump');
      expect(arrow.getAttribute('aria-hidden')).toBe('true');
      expect(point.querySelectorAll('button').length).toBe(0);
    }
  });

  it('hides the open icon of the notes page while the panel is open and gives it the focus back on close', async () => {
    await open();
    const page = TestBed.createComponent(NotesHeadHostComponent);
    await settle(page);
    const pageHost = page.nativeElement as HTMLElement;
    const icon = (): HTMLButtonElement | null => pageHost.querySelector('#briefing-open');
    icon()?.focus();
    icon()?.click();
    http.expectOne('/api/briefing').flush(answerOf());
    await settle(page);

    expect(pageHost.querySelector('#briefing-panel')).not.toBeNull();
    expect(icon()).toBeNull();

    (pageHost.querySelector('#briefing-close') as HTMLButtonElement).click();
    await settle(page);

    expect(icon()).not.toBeNull();
    expect(document.activeElement).toBe(icon());
  });
});
