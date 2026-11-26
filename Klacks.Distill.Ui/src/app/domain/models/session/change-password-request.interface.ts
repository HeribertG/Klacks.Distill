// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ChangePasswordRequest {
  readonly currentPassword: string;
  readonly newPassword: string;
}
