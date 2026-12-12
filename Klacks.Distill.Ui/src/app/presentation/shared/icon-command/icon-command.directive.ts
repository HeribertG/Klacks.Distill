// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The accessible name and the tone of a command that is an icon (commands are icons with a tooltip, never text buttons). It sits
 * on a real button that holds the icon as its content, so the button keeps its own type, class, disabled state and click handler:
 * `<button type="button" appIconCommand [label]="text" (click)="remove()"><fa-icon [icon]="faTrash" aria-hidden="true" /></button>`.
 * The label becomes both the tooltip (title) and the accessible name (aria-label). The look comes from the global style sheet
 * assets/standard-styles/standard-icon-command.scss, which styles the class icon-command; a component stylesheet never includes it and
 * overrides only what is special to it (size, margin).
 * @param label - The translated text of the command, with the name of its object where there is one
 * @param tone - default (grey), attention (the command is the next thing to do), danger (red on hover, for a real deletion), active (a state is on)
 */
import { Directive, input } from '@angular/core';
import { IconCommandTone } from './icon-command-tone.type';

@Directive({
  selector: 'button[appIconCommand]',
  host: {
    class: 'icon-command',
    '[class.tone-attention]': "tone() === 'attention'",
    '[class.tone-danger]': "tone() === 'danger'",
    '[class.tone-active]': "tone() === 'active'",
    '[attr.title]': 'label()',
    '[attr.aria-label]': 'label()',
  },
})
export class IconCommandDirective {
  readonly label = input.required<string>();
  readonly tone = input<IconCommandTone>('default');
}
