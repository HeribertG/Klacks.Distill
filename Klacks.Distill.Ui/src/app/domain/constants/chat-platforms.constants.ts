// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MessagePlatform } from '../models/shared/message-platform.type';

export const CHAT_PLATFORMS: readonly MessagePlatform[] = ['Slack', 'Telegram', 'Mastodon'];
export const SLACK_PLATFORM: MessagePlatform = 'Slack';
export const TELEGRAM_PLATFORM: MessagePlatform = 'Telegram';
export const MASTODON_PLATFORM: MessagePlatform = 'Mastodon';
