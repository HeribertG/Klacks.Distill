// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One topic of the explain icon: the translation key of the fixed question it sends and the name of the knowledge nugget of the
 * assistant that answers it (lower snake case, as the skill explain_distill names it).
 */
export interface ExplainTopicEntry {
  readonly questionKey: string;
  readonly knowledge: string;
}
