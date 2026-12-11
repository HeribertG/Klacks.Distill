// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: header on top, icon rail on the left (pages, and the profile at its foot), the page in the main area and the footer below. The assistant bar floats above the footer, over the foot of the main area; its code is loaded right after the first render (@defer), so it stays out of the initial bundle. The shell starts the reading of the open notifications for the bell in the header and of the briefing (its line and panel sit at the top of the main area, above the page) and stops both when the frame ends (sign-out). Above the briefing stand the security banners (F47): the warning when no security alert can reach the owner, the notice of what this session's sign-in cancelled, and the changes of the way in that a session signed in with a recovery code announced, with their cancel; they are deferred the same way (right after the first render). Every time the frame opens, it reports the UI language to the server, which makes the note language follow it unless the owner chose a note language (for example through the assistant); an error toast says when the report fails.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnDestroy, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { EMPTY, switchMap } from 'rxjs';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { NoteLanguageSyncService } from '../../../application/preferences/note-language-sync.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { ToastService } from '../../toast/toast.service';
import { BriefingBannerComponent } from '../briefing/briefing-banner.component';
import { BriefingPanelComponent } from '../briefing/briefing-panel.component';
import { AssistantBarComponent } from '../assistant-bar/assistant-bar.component';
import { AlertsMissingBannerComponent } from '../security-banners/alerts-missing-banner.component';
import { AnnouncedChangesBannerComponent } from '../security-banners/announced-changes-banner.component';
import { SignInCancelNoticeBannerComponent } from '../security-banners/sign-in-cancel-notice-banner.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';
import { NAV_BOTTOM_ITEMS, NAV_ITEMS } from '../nav/nav-items.constants';
import { NavComponent } from '../nav/nav.component';

@Component({
  selector: 'app-shell',
  imports: [
    HeaderComponent,
    NavComponent,
    FooterComponent,
    AssistantBarComponent,
    AlertsMissingBannerComponent,
    SignInCancelNoticeBannerComponent,
    AnnouncedChangesBannerComponent,
    BriefingBannerComponent,
    BriefingPanelComponent,
    RouterOutlet,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit, OnDestroy {
  private readonly notifications = inject(OwnerNotificationOverviewService);
  private readonly briefing = inject(BriefingService);
  private readonly language = inject(LanguageService);
  private readonly noteLanguage = inject(NoteLanguageSyncService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly navItems = NAV_ITEMS;
  readonly navBottomItems = NAV_BOTTOM_ITEMS;

  ngOnInit(): void {
    this.notifications.start();
    this.briefing.start();
    this.noteLanguage
      .follow(this.language.language())
      .pipe(
        switchMap((errorKey) => (errorKey === null ? EMPTY : this.translate.get(errorKey))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((text: string) => this.toast.showError(text));
  }

  ngOnDestroy(): void {
    this.notifications.stop();
    this.briefing.stop();
  }
}
