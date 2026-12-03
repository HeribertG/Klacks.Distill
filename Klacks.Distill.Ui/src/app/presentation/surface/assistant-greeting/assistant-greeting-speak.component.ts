// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The icon command that reads the start greeting aloud: a speaker while the voice is ready and the greeting is silent, a
 * crossed speaker while it is read (a click ends it). It is not shown at all while the voice is not ready or the switch for spoken
 * replies is off. The click handler itself starts the voice, as the audio of the browser needs a click; the greeting is never read
 * by itself.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ASSISTANT_GREETING_ICONS } from './assistant-greeting-icons.constants';

@Component({
  selector: 'app-assistant-greeting-speak',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './assistant-greeting-speak.component.html',
  styleUrl: './assistant-greeting-speak.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantGreetingSpeakComponent {
  protected readonly greeting = inject(StartGreetingService);
  protected readonly icons = ASSISTANT_GREETING_ICONS;
}
