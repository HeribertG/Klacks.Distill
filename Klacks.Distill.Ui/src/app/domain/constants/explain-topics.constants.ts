// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The topics of the explain icon: for each the translation key of the fixed question the icon sends to the assistant and the name
 * of the knowledge nugget that answers it. A question names only its topic, never a value of a field. The keys are written out in
 * full, so the i18n guard sees them; an API test checks that every nugget name is a topic of explain_distill. The channel setup
 * guide asks, for the kind it walks, the topic of that kind (CHANNEL_EXPLAIN_TOPICS).
 */
import { ExplainTopicEntry } from '../models/assistant/explain-topic-entry.interface';
import { ExplainTopic } from '../models/assistant/explain-topic.type';
import { SourceKind } from '../models/mailboxes/source-kind.type';

export const EXPLAIN_TOPICS: Readonly<Record<ExplainTopic, ExplainTopicEntry>> = {
  'ai-processing': { questionKey: 'assistant.explain.ai-processing', knowledge: 'what_goes_to_the_model' },
  'ai-providers': { questionKey: 'assistant.explain.ai-providers', knowledge: 'ai_providers_and_models' },
  'provider-discovery': { questionKey: 'assistant.explain.provider-discovery', knowledge: 'provider_discovery' },
  'token-budget': { questionKey: 'assistant.explain.token-budget', knowledge: 'token_budget' },
  'start-greeting': { questionKey: 'assistant.explain.start-greeting', knowledge: 'start_greeting' },
  briefing: { questionKey: 'assistant.explain.briefing', knowledge: 'briefing' },
  'automatic-reading': { questionKey: 'assistant.explain.automatic-reading', knowledge: 'automatic_reading' },
  'first-read': { questionKey: 'assistant.explain.first-read', knowledge: 'reading_passes' },
  passes: { questionKey: 'assistant.explain.passes', knowledge: 'reading_passes' },
  'given-up': { questionKey: 'assistant.explain.given-up', knowledge: 'reading_passes' },
  sources: { questionKey: 'assistant.explain.sources', knowledge: 'sources' },
  'mailbox-setup': { questionKey: 'assistant.explain.mailbox-setup', knowledge: 'mailbox_setup' },
  'microsoft-open-links': { questionKey: 'assistant.explain.microsoft-open-links', knowledge: 'microsoft_mailbox' },
  'microsoft-app-id': { questionKey: 'assistant.explain.microsoft-app-id', knowledge: 'own_application_ids' },
  'telegram-access': { questionKey: 'assistant.explain.telegram-access', knowledge: 'own_application_ids' },
  'mastodon-access': { questionKey: 'assistant.explain.mastodon-access', knowledge: 'own_application_ids' },
  'forum-access': { questionKey: 'assistant.explain.forum-access', knowledge: 'own_application_ids' },
  'slack-setup': { questionKey: 'assistant.explain.slack-setup', knowledge: 'channel_setup_tips' },
  'notify-only': { questionKey: 'assistant.explain.notify-only', knowledge: 'ai_exclusion_and_notify_only' },
  'linked-devices': { questionKey: 'assistant.explain.linked-devices', knowledge: 'sources' },
  'signal-helper': { questionKey: 'assistant.explain.signal-helper', knowledge: 'signal_helper_install' },
  'read-state': { questionKey: 'assistant.explain.read-state', knowledge: 'notes_and_states' },
  answered: { questionKey: 'assistant.explain.answered', knowledge: 'mail_answered_and_recheck' },
  'external-ai-tools': { questionKey: 'assistant.explain.external-ai-tools', knowledge: 'external_ai_tools' },
  'owner-notifications': { questionKey: 'assistant.explain.owner-notifications', knowledge: 'owner_notifications' },
  'sender-block': { questionKey: 'assistant.explain.sender-block', knowledge: 'sender_block_rules' },
  'private-destinations': { questionKey: 'assistant.explain.private-destinations', knowledge: 'approved_private_destinations' },
  'speech-name-list': { questionKey: 'assistant.explain.speech-name-list', knowledge: 'speech_name_list_and_correction' },
  'speech-cleanup': { questionKey: 'assistant.explain.speech-cleanup', knowledge: 'speech_cleanup' },
  microphone: { questionKey: 'assistant.explain.microphone', knowledge: 'microphone_input' },
  'spoken-replies': { questionKey: 'assistant.explain.spoken-replies', knowledge: 'spoken_replies' },
  vault: { questionKey: 'assistant.explain.vault', knowledge: 'channel_vault' },
  'vault-extension': { questionKey: 'assistant.explain.vault-extension', knowledge: 'channel_vault_extension' },
  'channel-guide': { questionKey: 'assistant.explain.channel-guide', knowledge: 'channel_setup_guide' },
  passkeys: { questionKey: 'assistant.explain.passkeys', knowledge: 'passkeys' },
  'two-factor': { questionKey: 'assistant.explain.two-factor', knowledge: 'two_factor_sign_in' },
  'sign-in-security': { questionKey: 'assistant.explain.sign-in-security', knowledge: 'sign_in_and_security' },
  'announced-changes': { questionKey: 'assistant.explain.announced-changes', knowledge: 'announced_changes' },
};

export const EXPLAIN_ASK_KEY = 'common.explanation.ask-assistant';

export const EXPLAIN_BUSY_KEY = 'common.explanation.assistant-busy';

export const CHANNEL_EXPLAIN_TOPICS: Readonly<Record<SourceKind, ExplainTopic>> = {
  Imap: 'mailbox-setup',
  Slack: 'slack-setup',
  Telegram: 'telegram-access',
  WhatsApp: 'linked-devices',
  Signal: 'signal-helper',
  Mastodon: 'mastodon-access',
  HackerNews: 'sources',
  Discourse: 'forum-access',
  Misskey: 'forum-access',
};
