// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the Telegram sign-in in the browser. The input rules mirror the checks of the API (TelegramSignInRules), so
 * nothing malformed leaves the browser: api_id 1 to 10 digits and a positive 32-bit number, api_hash 32 characters 0-9 and a-f,
 * phone number "+" and 8 to 15 digits, code 1 to 10 digits, two-step password 1 to 256 characters and not only white space.
 * The resend wait and whether a sign-in has ended come from the API's answers (resendAfterSeconds, X-Distill-Sign-In), never from
 * a value of this file. A waiting sign-in lives 600 seconds; an expiry more than one minute beyond that is refused as a clock
 * problem. A Retry-After or a resendAfterSeconds is used only up to 3600 seconds, the cap of the API. MY_TELEGRAM_URL is the
 * fixed page where the user gets his own api_id and api_hash. TICK_MILLISECONDS is the step of the countdown. CODE_DELIVERY_APP
 * and CODE_DELIVERY_SMS are the two codeDelivery values of a started sign-in that have a text of their own; any other value
 * gets the general "another way" text. SHOWN_PHONE_DIGITS is how many last digits of the typed number the code step shows.
 */
export const TelegramConstants = {
  MY_TELEGRAM_URL: 'https://my.telegram.org',
  API_ID_PATTERN: /^[0-9]{1,10}$/,
  API_ID_MAX: 2147483647,
  API_ID_INPUT_MAX_LENGTH: 16,
  API_HASH_PATTERN: /^[0-9a-f]{32}$/,
  API_HASH_INPUT_MAX_LENGTH: 64,
  PHONE_PATTERN: /^\+[0-9]{8,15}$/,
  PHONE_INPUT_MAX_LENGTH: 32,
  CODE_PATTERN: /^[0-9]{1,10}$/,
  CODE_INPUT_MAX_LENGTH: 16,
  PASSWORD_MAX_LENGTH: 256,
  SIGN_IN_LIFETIME_SECONDS: 600,
  EXPIRY_GRACE_SECONDS: 60,
  RETRY_AFTER_MIN_SECONDS: 1,
  WAIT_MAX_SECONDS: 3600,
  TICK_MILLISECONDS: 1000,
  CODE_DELIVERY_APP: 'App',
  CODE_DELIVERY_SMS: 'Sms',
  SHOWN_PHONE_DIGITS: 2,
} as const;
