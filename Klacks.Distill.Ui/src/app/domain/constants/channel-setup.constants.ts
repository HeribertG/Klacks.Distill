// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the channel setup guide: the prefixes of the server keys the UI translates (the guide's
 * own texts, the kind names and the explanations of a failure the setup playbooks name), the fallback text key, the text key of a
 * failure nobody explains yet, the text keys of a playbook's handover to the assistant, the key of a failed load or save, the targets of the assistant's navigate event (an add dialog, the guide), the label of the guide's close icon, the text keys of the unavailable reasons, the separator of a
 * list of names, and the views of the guide that are named in code (closed, later).
 */
import { ChannelGuideView } from '../models/channel-setup/channel-guide-view.type';
import { ChannelUnavailableReason } from '../models/channel-setup/channel-unavailable-reason.type';

export const CHANNEL_SETUP_KEY_PREFIXES: readonly string[] = [
  'channel-setup.',
  'account-kind.',
  'connection-test.kind.',
  'device-code.error.',
  'linked-device.error.',
  'linked-device.failure.',
  'last-error.',
];
export const CHANNEL_SETUP_TEXT_FALLBACK_KEY = 'channel-setup.text-missing';
export const CHANNEL_SETUP_ERROR_KEY = 'channel-setup.error';
export const SETUP_PLAYBOOK_UNEXPLAINED_KEY = 'setup-playbook.unexplained';
export const SETUP_PLAYBOOK_FALLBACK_KEYS = { taken: 'setup-playbook.fallback.taken', noAi: 'setup-playbook.fallback.no-ai' } as const;
export const ADD_ACCOUNT_NAVIGATION_TARGET = 'add_account';
export const CHANNEL_SETUP_NAVIGATION_TARGET = 'channel_setup';
export const CHANNEL_SETUP_CLOSE_KEY = 'channel-setup.close-later';
export const CHANNEL_NAME_SEPARATOR = ', ';

export const CHANNEL_UNAVAILABLE_KEYS: Readonly<Record<ChannelUnavailableReason, string>> = {
  HelperMissing: 'channel-setup.unavailable.helper-missing',
  HelperRejected: 'channel-setup.unavailable.helper-rejected',
};
export const CHANNEL_GUIDE_CLOSED_VIEW: ChannelGuideView = 'closed';
export const CHANNEL_GUIDE_LATER_VIEW: ChannelGuideView = 'later';
export const CHANNEL_GUIDE_SELECTION_VIEW: ChannelGuideView = 'selection';
