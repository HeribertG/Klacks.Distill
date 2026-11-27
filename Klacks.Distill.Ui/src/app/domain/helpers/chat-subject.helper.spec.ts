// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CHAT_THREAD_SUFFIX } from '../constants/chat-subject.constants';
import { threadLabelOf } from './chat-subject.helper';

describe('chat subject', () => {
  it('knows the exact suffix the API appends to the label of a thread', () => {
    expect(CHAT_THREAD_SUFFIX).toBe(' (Thread)');
  });

  it('strips the suffix from a thread label', () => {
    expect(threadLabelOf('#general (Thread)')).toBe('#general');
    expect(threadLabelOf('Anna Muster (Thread)')).toBe('Anna Muster');
  });

  it('keeps a label without the suffix as it is', () => {
    expect(threadLabelOf('#general')).toBe('#general');
    expect(threadLabelOf('#general (thread)')).toBe('#general (thread)');
    expect(threadLabelOf('#general (Thread) ')).toBe('#general (Thread) ');
  });

  it('strips only one suffix at the end', () => {
    expect(threadLabelOf('#a (Thread) (Thread)')).toBe('#a (Thread)');
  });

  it('gives an empty label for a label that is only the suffix or empty', () => {
    expect(threadLabelOf(' (Thread)')).toBe('');
    expect(threadLabelOf('')).toBe('');
  });
});
