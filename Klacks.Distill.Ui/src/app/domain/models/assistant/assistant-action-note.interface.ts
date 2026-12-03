// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A note an action card names: its id and the topic Distill read itself (never text of the model).
 */
export interface AssistantActionNote {
  readonly id: string;
  readonly topic: string;
}
