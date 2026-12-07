// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PageCommandMessage {
  type: string;
  refresh?: boolean;
  address?: string;
  code?: string;
  deviceName?: string;
  password?: string;
  oldPassword?: string;
  newPassword?: string;
  serviceKey?: string;
  loginUrl?: string;
  username?: string;
  siteOrigins?: string[];
  entryId?: string;
}
