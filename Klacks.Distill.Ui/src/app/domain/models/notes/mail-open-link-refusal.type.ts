// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type MailOpenLinkRefusal =
  | 'MessageGone'
  | 'Ambiguous'
  | 'OpenLinksNotSetUp'
  | 'OpenLinksNeedRenewal'
  | 'MailboxNeedsSignIn'
  | 'MicrosoftNotConfigured'
  | 'NoOpenLink'
  | 'NotMailNote'
  | 'GraphThrottled'
  | 'MicrosoftUnavailable'
  | 'MicrosoftAnswerRefused'
  | 'MicrosoftAppRejected';
