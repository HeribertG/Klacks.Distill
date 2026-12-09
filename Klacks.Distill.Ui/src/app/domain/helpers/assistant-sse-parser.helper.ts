// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the server-sent events of an assistant turn from text that arrives in pieces. parseSseText takes what is left from the
 * previous piece plus the new piece and returns the complete events and the incomplete rest, which belongs in front of the next
 * piece; a piece may end anywhere, also between the two line-break characters of a CRLF. An event is the lines
 * "event: name" and "data: json" up to a blank line. Comment lines, unknown event names and events whose data is not valid JSON of the
 * expected shape are skipped, never thrown; an error event with a code the client does not know is read as Internal; a done event
 * keeps skillsUsed only when it is a whole number of at least 0; an action event of the wrong shape (or a proposal without its id) is skipped.
 * A navigate event is read only when its target is exactly the add dialog and its kind is exactly one of the fixed source kinds, or
 * when its target is exactly the channel setup guide; any other navigate event is skipped.
 * @param pending - The text left over from the previous call (empty at the start)
 * @param piece - The newly decoded text
 */
import { AssistantEventNames } from '../constants/assistant.constants';
import { ADD_ACCOUNT_NAVIGATION_TARGET, CHANNEL_SETUP_NAVIGATION_TARGET } from '../constants/channel-setup.constants';
import { isSourceKind } from '../constants/source-kind-list.constants';
import { AssistantStreamEvent } from '../models/assistant/assistant-stream-event.type';
import { SseParseResult } from '../models/assistant/sse-parse-result.interface';
import { actionCardOf } from './assistant-action.helper';
import { isServerErrorCode } from './assistant-error-code.helper';

const FRAME_END = '\n\n';
const LINE_END = '\n';
const CARRIAGE_RETURN_LINE = /\r\n?/g;
const EVENT_PREFIX = 'event:';
const DATA_PREFIX = 'data:';
const COMMENT_PREFIX = ':';
const PREFIX_SPACE = ' ';

const fieldValue = (line: string, prefix: string): string => {
  const value = line.slice(prefix.length);
  return value.startsWith(PREFIX_SPACE) ? value.slice(PREFIX_SPACE.length) : value;
};

const isCount = (value: unknown): value is number => typeof value === 'number' && Number.isInteger(value) && value >= 0;

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

const toEvent = (name: string, data: unknown): AssistantStreamEvent | null => {
  if (!isRecord(data)) return null;
  switch (name) {
    case AssistantEventNames.STREAM_START:
      return { kind: 'start' };
    case AssistantEventNames.CONTENT:
      return typeof data['text'] === 'string' ? { kind: 'content', text: data['text'] } : null;
    case AssistantEventNames.FUNCTION_CALL:
      return typeof data['skill'] === 'string' ? { kind: 'function-call', skill: data['skill'] } : null;
    case AssistantEventNames.FUNCTION_RESULT:
      return typeof data['skill'] === 'string' && typeof data['success'] === 'boolean'
        ? { kind: 'function-result', skill: data['skill'], success: data['success'] }
        : null;
    case AssistantEventNames.DONE:
      return isCount(data['skillsUsed']) ? { kind: 'done', skillsUsed: data['skillsUsed'] } : { kind: 'done' };
    case AssistantEventNames.ERROR:
      return { kind: 'error', code: isServerErrorCode(data['code']) ? data['code'] : 'Internal' };
    case AssistantEventNames.ACTION_PROPOSED: {
      const card = actionCardOf(data, 'pending');
      return card === null || card.pendingId === null ? null : { kind: 'action-proposed', card };
    }
    case AssistantEventNames.ACTION_RESULT: {
      const card = actionCardOf(data, null);
      return card === null ? null : { kind: 'action-result', card };
    }
    case AssistantEventNames.NAVIGATE: {
      const kind = data['kind'];
      if (data['target'] === CHANNEL_SETUP_NAVIGATION_TARGET) return { kind: 'open-guide' };
      return data['target'] === ADD_ACCOUNT_NAVIGATION_TARGET && isSourceKind(kind) ? { kind: 'navigate', sourceKind: kind } : null;
    }
    default:
      return null;
  }
};

const parseFrame = (frame: string): AssistantStreamEvent | null => {
  let name = '';
  const dataLines: string[] = [];
  for (const line of frame.split(LINE_END)) {
    if (line.startsWith(COMMENT_PREFIX)) continue;
    if (line.startsWith(EVENT_PREFIX)) name = fieldValue(line, EVENT_PREFIX).trim();
    else if (line.startsWith(DATA_PREFIX)) dataLines.push(fieldValue(line, DATA_PREFIX));
  }
  if (name === '' || dataLines.length === 0) return null;
  try {
    return toEvent(name, JSON.parse(dataLines.join(LINE_END)) as unknown);
  } catch {
    return null;
  }
};

export function parseSseText(pending: string, piece: string): SseParseResult {
  const text = (pending + piece).replace(CARRIAGE_RETURN_LINE, (match, offset: number, whole: string) =>
    match === '\r' && offset + 1 === whole.length ? match : LINE_END,
  );
  const frames = text.split(FRAME_END);
  const rest = frames.pop() ?? '';
  const events = frames.map(parseFrame).filter((event): event is AssistantStreamEvent => event !== null);
  return { events, rest };
}
