// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The briefing panel at the top of the main area: the new notes since the owner's last look as short points, the urgent group
 * ("Dringend": importance 4 or 5, or due today or earlier) first, then the others ("Weitere"), in the order of the server (grouped by
 * sender). A point shows the sender (or "someone" when the name is empty) and the stored briefing sentence or, without one, the note's
 * title, always as plain text, and ends with an arrow (mirrored in right-to-left languages) that shows the row jumps to its card;
 * the whole row is the one button. A click on a point opens the notes page in the Open tab, newest first, with only the account
 * filter set to the note's account (the owner removes it as any filter), and asks it to bring that card into focus
 * (NoteFocusRequestService, asked once the navigation ends; a click while the same filtered list is shown navigates nowhere and the
 * router answers false, so the request also goes out whenever the notes page is the one shown; the page finds the page that holds it); the panel and the banner step aside without marking anything as
 * seen and without taking the focus back, so it stays on the card. Below
 * the points a line counts the new notes that are not shown. The icons: "Vorlesen" reads the briefing aloud through the local voice
 * (it needs a ready voice, like the speaker of an explanation, and is called in the click handler itself; while it reads it turns into
 * a stop icon), "Alle gesehen" marks the briefing as seen and closes it, and the close icon only closes it. Esc closes it too. When the
 * panel opens, the focus goes to its title; when it closes, the focus goes back to the command that opened it (when that command
 * was hidden and is shown again, as the open icon of the notes page is, to the element with its id), or to the banner command, or to
 * the open icon of the notes page.
 * @param groups - The non-empty groups of points
 * @param more - How many new notes the panel does not show
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DOCUMENT,
  effect,
  ElementRef,
  inject,
  Injector,
  untracked,
  viewChild,
} from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { Router } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { NoteFocusRequestService } from '../../../application/notes/note-focus-request.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { BRIEFING_SPEECH_ID } from '../../../domain/constants/briefing.constants';
import { NEWEST_NOTE_SORT, NOTE_FILTER_QUERY } from '../../../domain/constants/note-filter.constants';
import { NOTE_FILTER_RESET_QUERY } from '../../../domain/helpers/note-filter-query.helper';
import { BriefingPoint } from '../../../domain/models/briefing/briefing-point.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { BriefingGroup } from './briefing-group.interface';
import { BRIEFING_BANNER_OPEN_ID, BRIEFING_OPEN_ID } from './briefing-ids.constants';
import { BRIEFING_ICONS } from './briefing-icons.constants';
import {
  BRIEFING_OTHER_KEY,
  BRIEFING_READ_KEY,
  BRIEFING_SOMEONE_KEY,
  BRIEFING_SPOKEN_INTRO_KEY,
  BRIEFING_SPOKEN_INTRO_ONE_KEY,
  BRIEFING_SPOKEN_MORE_KEY,
  BRIEFING_SPOKEN_POINT_KEY,
  BRIEFING_STOP_KEY,
  BRIEFING_URGENT_KEY,
  BRIEFING_VOICE_NOT_READY_KEY,
} from './briefing-keys.constants';

const URGENT_GROUP = 'urgent';
const OTHER_GROUP = 'other';
const SPOKEN_SEPARATOR = ' ';
const NOTES_URL_PREFIX = `/${AppPaths.NOTES}`;

@Component({
  selector: 'app-briefing-panel',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './briefing-panel.component.html',
  styleUrl: './briefing-panel.component.scss',
  host: { '(keydown.escape)': 'close()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BriefingPanelComponent {
  protected readonly briefing = inject(BriefingService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly focusRequest = inject(NoteFocusRequestService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);
  private readonly title = viewChild<ElementRef<HTMLElement>>('panelTitle');

  protected readonly icons = BRIEFING_ICONS;
  protected readonly someoneKey = BRIEFING_SOMEONE_KEY;
  protected readonly groups = computed<readonly BriefingGroup[]>(() => {
    const points = this.briefing.answer()?.points ?? [];
    return [
      { key: URGENT_GROUP, titleKey: BRIEFING_URGENT_KEY, points: points.filter((point) => point.urgent) },
      { key: OTHER_GROUP, titleKey: BRIEFING_OTHER_KEY, points: points.filter((point) => !point.urgent) },
    ].filter((group) => group.points.length > 0);
  });
  protected readonly more = computed(() => {
    const answer = this.briefing.answer();
    return answer === null ? 0 : Math.max(0, answer.newCount - answer.points.length);
  });
  protected readonly reading = computed(() => this.speech.explanationSpoken() === BRIEFING_SPEECH_ID);
  protected readonly voiceReady = computed(() => this.speech.status()?.ready === true);
  protected readonly speakerKey = computed(() => {
    if (this.reading()) return BRIEFING_STOP_KEY;
    return this.voiceReady() ? BRIEFING_READ_KEY : BRIEFING_VOICE_NOT_READY_KEY;
  });

  private opener: HTMLElement | null = null;
  private wasOpen = false;

  constructor() {
    effect(() => {
      const open = this.briefing.panelOpen();
      untracked(() => (open ? this.focusTitle() : this.giveFocusBack()));
    });
  }

  private focusTitle(): void {
    const active = this.document.activeElement;
    this.opener = active instanceof HTMLElement && active !== this.document.body ? active : null;
    this.wasOpen = true;
    afterNextRender(() => this.title()?.nativeElement.focus(), { injector: this.injector });
  }

  private giveFocusBack(): void {
    if (!this.wasOpen) return;
    const opener = this.opener;
    this.opener = null;
    this.wasOpen = false;
    afterNextRender(
      () => {
        const fallbackIds = opener?.id ? [opener.id, BRIEFING_BANNER_OPEN_ID, BRIEFING_OPEN_ID] : [BRIEFING_BANNER_OPEN_ID, BRIEFING_OPEN_ID];
        const target = opener?.isConnected ? opener : this.firstPresent(fallbackIds);
        target?.focus();
      },
      { injector: this.injector },
    );
  }

  private firstPresent(ids: readonly string[]): HTMLElement | null {
    for (const id of ids) {
      const element = this.document.getElementById(id);
      if (element !== null) return element;
    }
    return null;
  }

  protected close(): void {
    if (this.reading()) this.speech.stop();
    this.briefing.closePanel();
  }

  protected markSeen(): void {
    if (this.reading()) this.speech.stop();
    this.briefing.markSeen();
  }

  protected read(): void {
    if (!this.voiceReady() || this.briefing.answer() === null) return;
    this.speech.readExplanation(BRIEFING_SPEECH_ID, this.spokenText());
  }

  protected stop(): void {
    this.speech.stop();
  }

  protected show(point: BriefingPoint): void {
    if (this.reading()) this.speech.stop();
    this.opener = null;
    this.wasOpen = false;
    this.briefing.putAside();
    void this.router
      .navigate(['/', AppPaths.NOTES], {
        queryParams: {
          ...NOTE_FILTER_RESET_QUERY,
          [NOTE_FILTER_QUERY.account]: point.sourceAccountId,
          [NOTE_FILTER_QUERY.state]: null,
          [NOTE_FILTER_QUERY.sort]: NEWEST_NOTE_SORT,
        },
      })
      .then((navigated) => {
        if (navigated !== false || this.router.url.startsWith(NOTES_URL_PREFIX)) this.focusRequest.request(point.messageRefId);
      });
  }

  private spokenText(): string {
    const answer = this.briefing.answer();
    if (answer === null) return '';
    const introKey = answer.newCount === 1 ? BRIEFING_SPOKEN_INTRO_ONE_KEY : BRIEFING_SPOKEN_INTRO_KEY;
    const parts = [this.translate.instant(introKey, { count: answer.newCount }) as string];
    for (const group of this.groups()) {
      for (const point of group.points) {
        const sender = point.senderName || (this.translate.instant(BRIEFING_SOMEONE_KEY) as string);
        parts.push(this.translate.instant(BRIEFING_SPOKEN_POINT_KEY, { sender, text: point.text }) as string);
      }
    }
    if (this.more() > 0) parts.push(this.translate.instant(BRIEFING_SPOKEN_MORE_KEY, { count: this.more() }) as string);
    return parts.join(SPOKEN_SEPARATOR);
  }
}
