// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { copyTextToClipboard } from './copy-text-to-clipboard.helper';

describe('copyTextToClipboard', () => {
  const withClipboard = async (clipboard: unknown, body: () => Promise<void>): Promise<void> => {
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
    try {
      await body();
    } finally {
      Reflect.deleteProperty(navigator, 'clipboard');
    }
  };

  it('is true only after the clipboard took the text', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    await withClipboard({ writeText }, async () => {
      expect(await copyTextToClipboard('ABCD')).toBe(true);
      expect(writeText).toHaveBeenCalledWith('ABCD');
    });
  });

  it('is false when the clipboard refuses', async () => {
    await withClipboard({ writeText: vi.fn().mockRejectedValue(new Error('denied')) }, async () => {
      expect(await copyTextToClipboard('ABCD')).toBe(false);
    });
  });

  it('is false when the clipboard throws at once', async () => {
    await withClipboard(
      {
        writeText: () => {
          throw new Error('blocked');
        },
      },
      async () => {
        expect(await copyTextToClipboard('ABCD')).toBe(false);
      },
    );
  });

  it('is false without a clipboard', async () => {
    await withClipboard(undefined, async () => {
      expect(await copyTextToClipboard('ABCD')).toBe(false);
    });
  });

  it.each(['', null, undefined])('is false for the text %j and never calls the clipboard', async (text) => {
    const writeText = vi.fn();
    await withClipboard({ writeText }, async () => {
      expect(await copyTextToClipboard(text)).toBe(false);
      expect(writeText).not.toHaveBeenCalled();
    });
  });
});
