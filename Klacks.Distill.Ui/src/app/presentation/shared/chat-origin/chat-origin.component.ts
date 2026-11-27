// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where a chat message came from, as plain text: the kind of conversation (direct message, group message, thread reply,
 * mention) and its label, for example "Direktnachricht: Anna" or "Erwähnung: #general". An empty label reads "ein
 * Gespräch"; without a kind, or with a kind this UI does not know, the label stands alone. The label comes from outside and
 * is only shown as text.
 * @param chatContext - The kind of conversation; null when the API gave none
 * @param label - The conversation label of the API (the subject field of a chat row); may be empty
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { ChatContext } from '../../../domain/models/shared/chat-context.type';
import { CHAT_CONTEXT_KEYS } from './chat-context-keys.constants';

@Component({
  selector: 'app-chat-origin',
  imports: [TranslateModule],
  templateUrl: './chat-origin.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChatOriginComponent {
  readonly chatContext = input<ChatContext | null>(null);
  readonly label = input('');

  readonly contextKey = computed(() => {
    const context = this.chatContext();
    return context !== null && Object.hasOwn(CHAT_CONTEXT_KEYS, context) ? CHAT_CONTEXT_KEYS[context] : null;
  });
}
