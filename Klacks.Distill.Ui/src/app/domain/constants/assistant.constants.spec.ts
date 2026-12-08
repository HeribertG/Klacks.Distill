// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ASSISTANT_CLIENT_ERROR_CODES, ASSISTANT_SERVER_ERROR_CODES } from './assistant-error-codes.constants';
import { ASSISTANT_ERROR_KEYS, ASSISTANT_SKILL_KEYS, AssistantEventNames } from './assistant.constants';

describe('assistant constants', () => {
  it('names the fifteen read and nine action skills of the API, each with its own label key', () => {
    expect(Object.keys(ASSISTANT_SKILL_KEYS).sort()).toEqual([
      'count_notes',
      'explain_distill',
      'get_assistant_state',
      'get_channel_setup',
      'get_note',
      'get_pipeline_status',
      'get_setup_playbook',
      'get_token_budget',
      'list_accounts',
      'list_bulk_messages',
      'list_failed_messages',
      'list_notes',
      'list_owner_notifications',
      'open_add_account',
      'search_notes',
      'set_automatic_reading',
      'set_daily_token_limit',
      'set_note_language',
      'set_notes_done',
      'set_notes_kept_open',
      'set_reading_interval',
      'set_reply_voice',
      'set_spoken_replies',
      'start_fetch_now',
    ]);
    expect(new Set(Object.values(ASSISTANT_SKILL_KEYS)).size).toBe(24);
  });

  it('has a text key for each of the nine codes of the API and the two of the client, all different', () => {
    expect(ASSISTANT_SERVER_ERROR_CODES.length).toBe(9);
    expect(Object.keys(ASSISTANT_ERROR_KEYS).sort()).toEqual([...ASSISTANT_SERVER_ERROR_CODES, ...ASSISTANT_CLIENT_ERROR_CODES].sort());
    expect(new Set(Object.values(ASSISTANT_ERROR_KEYS)).size).toBe(11);
  });

  it('uses the event names of the API', () => {
    expect(Object.values(AssistantEventNames)).toEqual([
      'stream_start',
      'content',
      'function_call',
      'function_result',
      'done',
      'error',
      'action_proposed',
      'action_result',
      'navigate',
    ]);
  });
});
