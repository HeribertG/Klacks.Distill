// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The position of the floating assistant bar as an offset in pixels from its default place (bottom centre of the main area).
 * clampBarOffset keeps the row of the bar fully inside the viewport (between the header and the footer, within the side
 * insets) and rounds to whole pixels; a row larger than the free area keeps its top left corner visible. offsetOf reads the
 * stored text "x,y" (anything else gives the default place), offsetValue is what is stored. moveOfKey turns an arrow key into a
 * step of the keyboard move (null for other keys). shiftBarRect moves a rectangle, to find the default place from the place where the
 * row is now. overlaySideOf puts the conversation overlay on the side of the row with more
 * free room.
 * @param offset - The offset from the default place, in pixels
 * @param base - The rectangle of the row at the default place (offset zero), in viewport pixels
 * @param viewport - The size of the viewport
 * @param stored - What the browser store returned; null when nothing is stored
 * @param key - The `key` of a keyboard event
 * @param row - The rectangle of the row where it is now
 * @param rect - A rectangle in viewport pixels
 * @param by - The distance to shift it by
 */
import { AssistantBarMoveKeys, AssistantBarPosition } from '../constants/assistant-bar-position.constants';
import { AssistantBarOffsetValue } from '../models/assistant/assistant-bar-offset-value.type';
import { AssistantBarOffset } from '../models/assistant/assistant-bar-offset.interface';
import { AssistantBarRect } from '../models/assistant/assistant-bar-rect.interface';
import { AssistantBarViewport } from '../models/assistant/assistant-bar-viewport.interface';
import { AssistantOverlaySide } from '../models/assistant/assistant-overlay-side.type';

export const BAR_HOME: AssistantBarOffset = { x: 0, y: 0 };

const STORED_OFFSET = /^(-?\d+),(-?\d+)$/;

const clampAxis = (value: number, low: number, high: number): number => Math.min(Math.max(value, low), Math.max(low, high));

export function clampBarOffset(offset: AssistantBarOffset, base: AssistantBarRect, viewport: AssistantBarViewport): AssistantBarOffset {
  const x = Number.isFinite(offset.x) ? offset.x : 0;
  const y = Number.isFinite(offset.y) ? offset.y : 0;
  return {
    x: Math.round(clampAxis(x, AssistantBarPosition.SIDE_INSET_PX - base.left, viewport.width - AssistantBarPosition.SIDE_INSET_PX - base.right)),
    y: Math.round(clampAxis(y, AssistantBarPosition.TOP_INSET_PX - base.top, viewport.height - AssistantBarPosition.BOTTOM_INSET_PX - base.bottom)),
  };
}

export function offsetOf(stored: string | null): AssistantBarOffset {
  const match = stored === null ? null : STORED_OFFSET.exec(stored.trim());
  if (match === null) return BAR_HOME;
  const offset = { x: Number(match[1]), y: Number(match[2]) };
  return Number.isSafeInteger(offset.x) && Number.isSafeInteger(offset.y) ? offset : BAR_HOME;
}

export function offsetValue(offset: AssistantBarOffset): AssistantBarOffsetValue {
  return `${Math.round(offset.x)},${Math.round(offset.y)}`;
}

export function isBarHome(offset: AssistantBarOffset): boolean {
  return offset.x === BAR_HOME.x && offset.y === BAR_HOME.y;
}

export function moveOfKey(key: string): AssistantBarOffset | null {
  if (!Object.hasOwn(AssistantBarMoveKeys, key)) return null;
  const direction = (AssistantBarMoveKeys as Readonly<Record<string, AssistantBarOffset>>)[key];
  return { x: direction.x * AssistantBarPosition.KEY_STEP_PX, y: direction.y * AssistantBarPosition.KEY_STEP_PX };
}

export function shiftBarRect(rect: AssistantBarRect, by: AssistantBarOffset): AssistantBarRect {
  return { left: rect.left + by.x, top: rect.top + by.y, right: rect.right + by.x, bottom: rect.bottom + by.y };
}

export function overlaySideOf(row: AssistantBarRect, viewport: AssistantBarViewport): AssistantOverlaySide {
  const above = row.top - AssistantBarPosition.TOP_INSET_PX;
  const below = viewport.height - AssistantBarPosition.BOTTOM_INSET_PX - row.bottom;
  return below > above ? 'below' : 'above';
}
