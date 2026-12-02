// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of a typed Hacker News user name before anything is sent, as an i18n key (null = fine): after the spaces at its ends are
 * removed (the API removes them as well) it must not be empty and must have 1 to 32 ASCII letters, digits, "-" or "_". The case is
 * never changed, because Hacker News tells "pg" and "Pg" apart; whether the name exists is decided by Hacker News through the API.
 * @param userName - The text of the user name field
 */
import { HackerNewsConstants } from '../constants/hacker-news.constants';

const EMPTY_KEY = 'hacker-news-add.error.name-empty';
const INVALID_KEY = 'hacker-news-add.error.name-invalid';
const USER_NAME_SHAPE = new RegExp(`^[A-Za-z0-9_-]{1,${HackerNewsConstants.USER_NAME_MAX_LENGTH}}$`);

export function hackerNewsUserNameErrorKey(userName: string): string | null {
  const trimmed = userName.trim();
  if (trimmed === '') return EMPTY_KEY;
  return USER_NAME_SHAPE.test(trimmed) ? null : INVALID_KEY;
}
