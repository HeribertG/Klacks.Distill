// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The position of the floating assistant bar as an offset in pixels from its default place (bottom centre of the main area).
 * clampBarOffset keeps the row of the bar fully inside the bounds (the main content area, so never over the rail, the header, the
 * navigation or the footer) and rounds to whole pixels; a row larger than the free area keeps its top left corner visible. offsetOf reads the
 * stored text "x,y" (anything else gives the default place), offsetValue is what is stored. moveOfKey turns an arrow key into a
 * step of the keyboard move (null for other keys). shiftBarRect moves a rectangle, to find the default place from the place where the
 * row is now. overlayPlacementOf puts the conversation overlay on the side of the row with more
 * free room and says how much room that side has.
 * @param offset - The offset from the default place, in pixels
 * @param base - The rectangle of the row at the default place (offset zero), in viewport pixels
 * @param bounds - The rectangle the row must stay inside, in viewport pixels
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
import { AssistantOverlayPlacement } from '../models/assistant/assistant-overlay-placement.interface';

export const BAR_HOME: AssistantBarOffset = { x: 0, y: 0 };

const STORED_OFFSET = /^(-?\d+),(-?\d+)$/;

const clampAxis = (value: number, low: number, high: number): number => Math.min(Math.max(value, low), Math.max(low, high));

export function clampBarOffset(offset: AssistantBarOffset, base: AssistantBarRect, bounds: AssistantBarRect): AssistantBarOffset {
  const x = Number.isFinite(offset.x) ? offset.x : 0;
  const y = Number.isFinite(offset.y) ? offset.y : 0;
  return {
    x: Math.round(clampAxis(x, bounds.left - base.left, bounds.right - base.right)),
    y: Math.round(clampAxis(y, bounds.top - base.top, bounds.bottom - base.bottom)),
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

export function overlayPlacementOf(row: AssistantBarRect, bounds: AssistantBarRect): AssistantOverlayPlacement {
  const above = Math.max(0, row.top - bounds.top);
  const below = Math.max(0, bounds.bottom - row.bottom);
  return below > above ? { side: 'below', space: below } : { side: 'above', space: above };
}
