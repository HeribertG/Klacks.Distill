// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface EntrySummary {
  id: string;
  serviceKey: string;
  loginUrl: string | null;
  loginOrigin: string | null;
  username: string | null;
  siteOrigins: string[] | null;
}
