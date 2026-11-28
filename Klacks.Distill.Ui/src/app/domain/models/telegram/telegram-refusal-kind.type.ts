// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type TelegramRefusalKind =
  | 'ApiCredentialsInvalid'
  | 'ApiIdPublished'
  | 'PhoneNumberInvalid'
  | 'PhoneNumberBanned'
  | 'NotRegistered'
  | 'CodeInvalid'
  | 'PasswordInvalid'
  | 'WrongAccount'
  | 'AccountAlreadyExists'
  | 'EmailLoginRequired'
  | 'TryMuchLater'
  | 'SessionMayRemain'
  | 'RenewalSuperseded'
  | 'TooManyWaiting'
  | 'NoFurtherDelivery';
