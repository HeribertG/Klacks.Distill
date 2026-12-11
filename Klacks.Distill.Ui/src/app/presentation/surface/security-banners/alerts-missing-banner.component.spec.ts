// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { OwnerNotificationOverview } from '../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AlertsMissingBannerComponent } from './alerts-missing-banner.component';

describe('AlertsMissingBannerComponent', () => {
  let fixture: ComponentFixture<AlertsMissingBannerComponent>;
  let host: HTMLElement;
  let overview: WritableSignal<OwnerNotificationOverview | null>;

  beforeEach(async () => {
    overview = signal<OwnerNotificationOverview | null>(null);
    TestBed.configureTestingModule({
      imports: [AlertsMissingBannerComponent],
      providers: [provideRouter([]), englishTranslation(), { provide: OwnerNotificationOverviewService, useValue: { overview } }],
    });
    useEnglish();
    fixture = TestBed.createComponent(AlertsMissingBannerComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  it('says nothing before the first overview has arrived', () => {
    expect(host.querySelector('#alerts-missing-banner')).toBeNull();
  });

  it('warns on every page that announced changes cannot reach the owner while no security alert can be delivered', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: false }));
    await settle(fixture);

    expect(textOf(host.querySelector('#alerts-missing-banner'))).toContain('announced changes');
    expect(host.querySelector('#alerts-missing-banner-link')?.getAttribute('href')).toBe('/settings#notifications');
  });

  it('stays hidden while security alerts reach the owner', async () => {
    overview.set(ownerNotificationOverviewOf({ securityAlertsReady: true }));
    await settle(fixture);

    expect(host.querySelector('#alerts-missing-banner')).toBeNull();
  });
});
