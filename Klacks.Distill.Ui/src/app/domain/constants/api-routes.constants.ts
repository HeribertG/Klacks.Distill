// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const ApiRoutes = {
  PREFIX: '/api',
  SESSION: '/api/session',
  SESSION_SETUP: '/api/session/setup',
  SESSION_SETUP_CODE: '/api/session/setup/code',
  SESSION_SETUP_AUTHENTICATOR: '/api/session/setup/authenticator',
  SESSION_SETUP_PASSKEY_OPTIONS: '/api/session/setup/passkey/options',
  SESSION_LOGIN: '/api/session/login',
  SESSION_LOGOUT: '/api/session/logout',
  SESSION_PASSWORD: '/api/session/password',
  SESSION_DEVICES: '/api/session/devices',
  SESSION_EVENTS: '/api/session/events',
  SESSION_STEP_UP: '/api/session/step-up',
  SESSION_SECOND_FACTOR: '/api/session/second-factor',
  SESSION_TOTP: '/api/session/totp',
  SESSION_TOTP_ENROLMENT: '/api/session/totp/enrolment',
  SESSION_TOTP_DISABLE: '/api/session/totp/disable',
  SESSION_RECOVERY_CODES: '/api/session/recovery-codes',
  SESSION_PASSKEY_OPTIONS: '/api/session/passkey/options',
  SESSION_PASSKEY: '/api/session/passkey',
  SESSION_STEP_UP_PASSKEY_OPTIONS: '/api/session/step-up/passkey/options',
  SESSION_STEP_UP_PASSKEY: '/api/session/step-up/passkey',
  SESSION_PASSKEYS: '/api/session/passkeys',
  SESSION_PASSKEYS_OPTIONS: '/api/session/passkeys/options',
  SESSION_LOCKS: '/api/session/locks',
  SESSION_PENDING_CHANGES: '/api/session/pending-changes',
  SESSION_PENDING_CHANGES_CANCEL: '/api/session/pending-changes/cancel',
  SESSION_PENDING_CHANGES_NOTICE: '/api/session/pending-changes/notice',
  PROFILE_PICTURE: '/api/profile/picture',
  SPEECH_SETTINGS: '/api/speech/settings',
  SPEECH_STATUS: '/api/speech/status',
  SPEECH_TRANSCRIBE: '/api/speech/transcribe',
  SPEECH_SYNTHESIZE: '/api/speech/synthesize',
  SPEECH_VOICE: '/api/speech/voice',
  SPEECH_GLOSSARY: '/api/speech/glossary',
  SENDER_BLOCK_RULES: '/api/sender-block-rules',
  PRIVATE_DESTINATIONS: '/api/private-destinations',
  PRIVATE_DESTINATIONS_RESOLVE: '/api/private-destinations/resolve',
  NOTES: '/api/notes',
  NOTES_COUNTS: '/api/notes/counts',
  NOTES_DONE: '/api/notes/done',
  SOURCE_ACCOUNTS: '/api/source-accounts',
  MAILBOX_PROPOSAL: '/api/mailbox-settings/proposal',
  MICROSOFT_SIGN_INS: '/api/microsoft-sign-ins',
  MICROSOFT_SIGN_IN_SETTINGS: '/api/microsoft-sign-in/settings',
  TELEGRAM_SIGN_INS: '/api/telegram-sign-ins',
  SLACK_ACCOUNTS: '/api/slack-accounts',
  MASTODON_ACCOUNTS: '/api/mastodon-accounts',
  HACKER_NEWS_ACCOUNTS: '/api/hacker-news-accounts',
  DISCOURSE_ACCOUNTS: '/api/discourse-accounts',
  LINKED_DEVICE_HELPERS: '/api/linked-device-helpers',
  LINKED_DEVICE_SIGNAL_INSTALL: '/api/linked-device-helpers/signal/install',
  LINKED_DEVICE_LINKS: '/api/linked-device-links',
  LINKED_DEVICE_SESSIONS: '/api/linked-device-sessions',
  MCP_SETTINGS: '/api/mcp/settings',
  MCP_KEYS: '/api/mcp/tokens',
  DISCOURSE_AUTHORISATIONS: '/api/discourse-accounts/authorisations',
  MISSKEY_ACCOUNTS: '/api/misskey-accounts',
  MISSKEY_AUTHORISATIONS: '/api/misskey-accounts/authorisations',
  SLACK_APP_MANIFEST: '/api/slack/app-manifest',
  MESSAGES_BULK: '/api/messages/bulk',
  MESSAGES_FAILED: '/api/messages/failed',
  LLM_PROVIDERS: '/api/llm/providers',
  LLM_ADMINISTRATION: '/api/llm/administration',
  LLM_PROVIDERS_DISCOVER: '/api/llm/providers/discover',
  LLM_MODELS: '/api/llm/models',
  LLM_MODELS_SYNC: '/api/llm/models/sync',
  LLM_MODELS_SYNC_LOG: '/api/llm/models/sync-log',
  SETTINGS: '/api/settings',
  SETTINGS_POLLING: '/api/settings/polling',
  SETTINGS_BRIEFING: '/api/settings/briefing',
  BRIEFING: '/api/briefing',
  BRIEFING_SEEN: '/api/briefing/seen',
  SETTINGS_NOTE_LANGUAGE_UI_LANGUAGE: '/api/settings/note-language/ui-language',
  PIPELINE_START: '/api/pipeline/start',
  PIPELINE_STATUS: '/api/pipeline/status',
  ASSISTANT_TURNS: '/api/assistant/turns',
  ASSISTANT_HISTORY: '/api/assistant/history',
  ASSISTANT_ACTIONS: '/api/assistant/actions',
  ASSISTANT_WELCOME: '/api/assistant/welcome',
  OWNER_NOTIFICATIONS_SETTINGS: '/api/owner-notifications/settings',
  OWNER_NOTIFICATIONS_LANGUAGE: '/api/owner-notifications/language',
  OWNER_NOTIFICATIONS_PAIRING: '/api/owner-notifications/pairing',
  OWNER_NOTIFICATIONS_PAIRING_CHECK: '/api/owner-notifications/pairing/check',
  OWNER_NOTIFICATIONS_PAIRING_CONFIRM: '/api/owner-notifications/pairing/confirm',
  OWNER_NOTIFICATIONS_RECIPIENT: '/api/owner-notifications/recipient',
  OWNER_NOTIFICATIONS_TEST: '/api/owner-notifications/test',
  OWNER_NOTIFICATIONS_OPEN: '/api/owner-notifications/open',
  CHANNEL_SETUP: '/api/channel-setup',
  CHANNEL_SETUP_AUTO_OPEN: '/api/channel-setup/auto-open',
  CHANNEL_SETUP_CHOOSE: '/api/channel-setup/choose',
  CHANNEL_SETUP_POSTPONE: '/api/channel-setup/postpone',
  CHANNEL_SETUP_FINISH: '/api/channel-setup/finish',
  SETUP_PLAYBOOK_RUN: '/api/setup-playbook/run',
  SETUP_PLAYBOOK_PROVIDER: '/api/setup-playbook/run/provider',
  VAULT: '/api/vault',
  VAULT_PAIRING_CODE: '/api/vault/pairing-code',
  VAULT_EXTENSION: '/api/vault/extension',
} as const;

export const ANONYMOUS_SESSION_ROUTES: readonly string[] = [
  ApiRoutes.SESSION,
  ApiRoutes.SESSION_SETUP,
  ApiRoutes.SESSION_SETUP_AUTHENTICATOR,
  ApiRoutes.SESSION_LOGIN,
  ApiRoutes.SESSION_LOGOUT,
  ApiRoutes.SESSION_PASSKEY_OPTIONS,
  ApiRoutes.SESSION_PASSKEY,
];

/** Routes whose body carries a one-time authenticator code: after a step-up their request is not sent again (the code is used up). */
export const ONE_TIME_CODE_ROUTES: readonly string[] = [
  ApiRoutes.SESSION_TOTP_ENROLMENT,
  ApiRoutes.SESSION_TOTP_DISABLE,
  ApiRoutes.SESSION_RECOVERY_CODES,
];

const segment = (value: string): string => encodeURIComponent(value);

export const passkeyUrl = (id: string): string => `${ApiRoutes.SESSION_PASSKEYS}/${segment(id)}`;
export const profilePictureUrl = (version: number): string => `${ApiRoutes.PROFILE_PICTURE}?v=${version}`;
export const sourceAccountUrl = (id: string): string => `${ApiRoutes.SOURCE_ACCOUNTS}/${segment(id)}`;
export const noteDoneUrl = (messageRefId: string): string => `${ApiRoutes.NOTES}/${segment(messageRefId)}/done`;
export const noteKeptOpenUrl = (messageRefId: string): string => `${ApiRoutes.NOTES}/${segment(messageRefId)}/kept-open`;
export const noteOpenLinkUrl = (messageRefId: string): string => `${ApiRoutes.NOTES}/${segment(messageRefId)}/open-link`;
export const senderBlockRuleUrl = (id: string): string => `${ApiRoutes.SENDER_BLOCK_RULES}/${segment(id)}`;
export const privateDestinationUrl = (id: string): string => `${ApiRoutes.PRIVATE_DESTINATIONS}/${segment(id)}`;
export const noteRecheckUrl = (messageRefId: string): string => `${ApiRoutes.NOTES}/${segment(messageRefId)}/recheck`;
export const sourceAccountTestUrl = (id: string): string => `${sourceAccountUrl(id)}/test`;
export const sourceAccountPasswordUrl = (id: string): string => `${sourceAccountUrl(id)}/password`;
export const sourceAccountConnectionUrl = (id: string): string => `${sourceAccountUrl(id)}/connection`;
export const sourceAccountHaltReleaseUrl = (id: string): string => `${sourceAccountUrl(id)}/sign-in-halt/release`;
export const sourceAccountProcessingModeUrl = (id: string): string => `${sourceAccountUrl(id)}/processing-mode`;
export const sourceAccountDisplayNameUrl = (id: string): string => `${sourceAccountUrl(id)}/display-name`;
export const sourceAccountIconUrl = (id: string): string => `${sourceAccountUrl(id)}/icon`;
export const sourceAccountStepBackUrl = (id: string): string => `${sourceAccountUrl(id)}/step-back-when-read`;
export const sourceAccountStepBackAnsweredUrl = (id: string): string => `${sourceAccountUrl(id)}/step-back-when-answered`;
export const sourceAccountOpenLinksDeclinedUrl = (id: string): string => `${sourceAccountUrl(id)}/open-links-declined`;
export const mastodonAccountTokenUrl = (id: string): string => `${ApiRoutes.MASTODON_ACCOUNTS}/${segment(id)}/token`;
export const discourseRenewUrl = (accountId: string): string => `${ApiRoutes.DISCOURSE_ACCOUNTS}/${segment(accountId)}/authorisations`;
export const discourseAuthorisationUrl = (attemptId: string): string => `${ApiRoutes.DISCOURSE_ACCOUNTS}/authorisations/${segment(attemptId)}`;
export const discoursePollUrl = (attemptId: string): string => `${discourseAuthorisationUrl(attemptId)}/poll`;
export const misskeyRenewUrl = (accountId: string): string => `${ApiRoutes.MISSKEY_ACCOUNTS}/${segment(accountId)}/authorisations`;
export const misskeyAuthorisationUrl = (attemptId: string): string => `${ApiRoutes.MISSKEY_ACCOUNTS}/authorisations/${segment(attemptId)}`;
export const misskeyPollUrl = (attemptId: string): string => `${misskeyAuthorisationUrl(attemptId)}/poll`;
export const linkedDeviceLinkUrl = (linkId: string): string => `${ApiRoutes.LINKED_DEVICE_LINKS}/${segment(linkId)}`;
export const linkedDeviceLinkCancelUrl = (linkId: string): string => `${linkedDeviceLinkUrl(linkId)}/cancel`;
export const linkedDeviceRelinkUrl = (accountId: string): string => `${ApiRoutes.LINKED_DEVICE_LINKS}/accounts/${segment(accountId)}`;
export const linkedDeviceRestartUrl = (accountId: string): string => `${ApiRoutes.LINKED_DEVICE_SESSIONS}/${segment(accountId)}/restart`;
export const mcpKeyUrl = (id: string): string => `${ApiRoutes.MCP_KEYS}/${segment(id)}`;
export const slackAccountTokenUrl = (id: string): string => `${ApiRoutes.SLACK_ACCOUNTS}/${segment(id)}/token`;
export const microsoftRenewUrl = (accountId: string): string => `${ApiRoutes.MICROSOFT_SIGN_INS}/accounts/${segment(accountId)}`;
export const microsoftOpenLinksUrl = (accountId: string): string => `${microsoftRenewUrl(accountId)}/open-links`;
export const microsoftCompleteUrl = (signInId: string): string => `${ApiRoutes.MICROSOFT_SIGN_INS}/${segment(signInId)}/complete`;
export const telegramRenewUrl = (accountId: string): string => `${ApiRoutes.TELEGRAM_SIGN_INS}/accounts/${segment(accountId)}`;
export const telegramCodeUrl = (signInId: string): string => `${ApiRoutes.TELEGRAM_SIGN_INS}/${segment(signInId)}/code`;
export const telegramResendUrl = (signInId: string): string => `${telegramCodeUrl(signInId)}/resend`;
export const telegramPasswordUrl = (signInId: string): string => `${ApiRoutes.TELEGRAM_SIGN_INS}/${segment(signInId)}/password`;
export const telegramCancelUrl = (signInId: string): string => `${ApiRoutes.TELEGRAM_SIGN_INS}/${segment(signInId)}/cancel`;
export const llmProviderUrl = (providerId: string): string => `${ApiRoutes.LLM_PROVIDERS}/${segment(providerId)}`;
export const llmProviderModelsSyncUrl = (providerId: string): string => `${llmProviderUrl(providerId)}/models/sync`;
export const llmModelUrl = (modelId: string): string => `${ApiRoutes.LLM_MODELS}/${segment(modelId)}`;
export const llmModelDefaultUrl = (modelId: string): string => `${llmModelUrl(modelId)}/default`;
export const llmModelEnabledUrl = (modelId: string): string => `${llmModelUrl(modelId)}/enabled`;
export const channelSetupSkipUrl = (kind: string): string => `${ApiRoutes.CHANNEL_SETUP}/skip/${segment(kind)}`;
export const vaultDeviceUrl = (id: string): string => `${ApiRoutes.VAULT}/devices/${segment(id)}`;
