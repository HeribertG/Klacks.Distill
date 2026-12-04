// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { expandedExplanationsOf, isExplanationId, toExpandedExplanationsValue } from './expanded-explanations.helper';

describe('expanded explanations', () => {
  it('reads the stored ids and drops anything that is not an id', () => {
    expect([...expandedExplanationsOf('ai-intro,budget-hint,,Mail text,<b>')]).toEqual(['ai-intro', 'budget-hint']);
    expect(expandedExplanationsOf(null).size).toBe(0);
  });

  it('writes only ids, sorted and joined by commas', () => {
    expect(toExpandedExplanationsValue(['voice-hint', 'ai-intro', 'not an id'])).toBe('ai-intro,voice-hint');
  });

  it('accepts lower-case words joined by single hyphens only', () => {
    expect(isExplanationId('voice-replies-hint')).toBe(true);
    expect(isExplanationId('-hint')).toBe(false);
    expect(isExplanationId('Hint')).toBe(false);
  });
});
