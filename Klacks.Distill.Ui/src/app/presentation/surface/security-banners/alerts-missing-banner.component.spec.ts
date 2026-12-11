// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { OwnerNotificationOverview } from '../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { VoiceStatus } from '../../../domain/models/speech/voice-status.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AlertsMissingBannerComponent } from './alerts-missing-banner.component';

describe('AlertsMissingBannerComponent', () => {
  let fixture: ComponentFixture<AlertsMissingBannerComponent>;
  let host: HTMLElement;
  let overview: WritableSignal<OwnerNotificationOverview | null>;
  let status: WritableSignal<VoiceStatus | null>;
  let explanationSpoken: WritableSignal<string | null>;
  let readExplanation: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    overview = signal<OwnerNotificationOverview | null>(null);
    status = signal<VoiceStatus | null>(null);
    explanationSpoken = signal<string | null>(null);
    readExplanation = vi.fn();
    TestBed.configureTestingModule({
      imports: [AlertsMissingBannerComponent],
      providers: [provideRouter([]), englishTranslation(), { provide: OwnerNotificationOverviewService, useValue: { overview } },
        { provide: AssistantSpeechService, useValue: { status, explanationSpoken, readExplanation, stop: vi.fn() } },
      ],
    });
    useEnglish();
    fixture = TestBed.createComponent(AlertsMissingBannerComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  it('says nothing before the first overview has arrived', () => {
    expect(host.querySelector('#alerts-missing-banner')).toBeNull();
  });

  it('shows a yellow notice on every page while no security alert can be delivered', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: false }));
    await settle(fixture);

    const banner = host.querySelector('#alerts-missing-banner');
    expect(textOf(banner)).toContain('sign-in by somebody else');
    expect(banner?.classList.contains('warning')).toBe(true);
    expect(banner?.classList.contains('danger')).toBe(false);
    expect(host.querySelector('#alerts-missing-banner-link')?.getAttribute('href')).toBe('/settings#notifications');
  });

  it('offers no speaker while the voice is not ready', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: false }));
    await settle(fixture);

    expect(host.querySelector('#alerts-missing-banner-speak')).toBeNull();
  });

  it('reads the fixed explanation aloud when the voice is ready', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: false }));
    status.set({ ready: true } as VoiceStatus);
    await settle(fixture);

    (host.querySelector('#alerts-missing-banner-speak') as HTMLButtonElement).click();

    expect(readExplanation).toHaveBeenCalledWith('alerts-missing-banner', expect.stringContaining('This is not an alarm'));
  });

  it('stays hidden while security alerts reach the owner', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: true }));
    await settle(fixture);

    expect(host.querySelector('#alerts-missing-banner')).toBeNull();
  });
});
