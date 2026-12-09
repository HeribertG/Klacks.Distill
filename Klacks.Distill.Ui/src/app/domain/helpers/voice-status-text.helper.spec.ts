// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { VoiceStatus } from '../models/speech/voice-status.interface';
import { voiceStatusTextKey } from './voice-status-text.helper';

const status = (ready: boolean, reason: string | null): VoiceStatus => ({
  ready,
  reason,
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  models: 'Ready',
});

describe('voiceStatusTextKey', () => {
  it.each([
    [null, 'settings.speech.voice-unknown'],
    [status(true, null), 'settings.speech.voice-ready'],
    [status(false, 'NotConfigured'), 'settings.speech.voice-not-configured'],
    [status(false, 'VoiceNotInstalled'), 'speech.voice-error.voice-not-installed'],
    [status(false, 'ModelsInstalling'), 'speech.models.installing'],
    [status(false, 'ModelsInstallRetrying'), 'speech.models.retrying'],
    [status(false, 'Unreachable'), 'settings.speech.voice-unreachable'],
    [status(false, 'Refused'), 'settings.speech.voice-refused'],
    [status(false, 'BadAnswer'), 'settings.speech.voice-refused'],
    [status(false, null), 'settings.speech.voice-not-configured'],
    [status(false, 'Something'), 'settings.speech.voice-not-configured'],
  ])('maps %j to %s', (value, key) => {
    expect(voiceStatusTextKey(value)).toBe(key);
  });
});
