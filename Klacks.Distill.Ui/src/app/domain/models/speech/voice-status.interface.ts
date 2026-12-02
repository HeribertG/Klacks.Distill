// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface VoiceStatus {
  readonly ready: boolean;
  readonly reason: string | null;
  readonly spokenReplies: boolean;
  readonly replyVoice: string;
}
