// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: header on top, icon rail on the left (pages, and the profile at its foot), the page in the main area and the footer below. The assistant bar floats above the footer, over the foot of the main area; its code is loaded right after the first render (@defer), so it stays out of the initial bundle. The shell starts the reading of the open notifications for the bell in the header and stops it when the frame ends (sign-out). When the frame opens for the first time in this browser, it also makes the note language follow the UI language if the stored one differs (an error toast says when that fails); later loads leave a note language set elsewhere alone.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnDestroy, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { EMPTY, switchMap } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { NoteLanguageSyncService } from '../../../application/preferences/note-language-sync.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { ToastService } from '../../toast/toast.service';
import { AssistantBarComponent } from '../assistant-bar/assistant-bar.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';
import { NAV_BOTTOM_ITEMS, NAV_ITEMS } from '../nav/nav-items.constants';
import { NavComponent } from '../nav/nav.component';

@Component({
  selector: 'app-shell',
  imports: [HeaderComponent, NavComponent, FooterComponent, AssistantBarComponent, RouterOutlet],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit, OnDestroy {
  private readonly notifications = inject(OwnerNotificationOverviewService);
  private readonly language = inject(LanguageService);
  private readonly noteLanguage = inject(NoteLanguageSyncService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly navItems = NAV_ITEMS;
  readonly navBottomItems = NAV_BOTTOM_ITEMS;

  ngOnInit(): void {
    this.notifications.start();
    this.noteLanguage
      .alignOnce(this.language.language())
      .pipe(
        switchMap((errorKey) => (errorKey === null ? EMPTY : this.translate.get(errorKey))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((text: string) => this.toast.showError(text));
  }

  ngOnDestroy(): void {
    this.notifications.stop();
  }
}
