// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SlackAccountCreated {
  readonly accountId: string;
  readonly workspaceName: string;
  readonly workspaceDomain: string;
  readonly slackUserName: string;
}
