// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface EntryDraft {
  serviceKey: string;
  loginUrl: string;
  username: string;
  password: string;
  siteOrigins: string[];
}
