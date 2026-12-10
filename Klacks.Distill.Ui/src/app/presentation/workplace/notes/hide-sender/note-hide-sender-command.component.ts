// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The command "Solche nicht mehr in Distill" of a mail note, as an icon with a tooltip in the top right of the card header, before
 * the state commands (commands are icons, never text buttons). The page shows it only for a mail note with a sender address whose
 * sender did not fail the check of the service (offersHideSender). A click emits requested; the page opens the dialog with its own
 * injector, so the dialog stays open when the card leaves the list meanwhile (a recheck when the window gets the focus back).
 * @param busy - True while an action of this note is in flight: the command is then aria-disabled and ignores a click
 * @param requested - Emits when the owner asks to hide such mails
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { HIDE_SENDER_ICON } from './hide-sender.constants';

@Component({
  selector: 'app-note-hide-sender-command',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './note-hide-sender-command.component.html',
  styleUrl: './note-hide-sender-command.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteHideSenderCommandComponent {
  readonly busy = input(false);
  readonly requested = output();

  protected readonly icon = HIDE_SENDER_ICON;

  protected choose(): void {
    if (!this.busy()) this.requested.emit();
  }
}
