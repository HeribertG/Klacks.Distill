// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface Toast {
  id: string;
  textOrTpl: string;
  classname?: string;
  delay?: number;
  actionText?: string;
  action?: () => void;
}
