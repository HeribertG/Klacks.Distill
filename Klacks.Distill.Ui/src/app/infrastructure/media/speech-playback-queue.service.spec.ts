// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import type { Mock } from 'vitest';
import { AssistantSpeech } from '../../domain/constants/assistant-speech.constants';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { SpeechPlaybackQueueService } from './speech-playback-queue.service';

const wav = (size = 4): ArrayBuffer => new Uint8Array(size).buffer;

describe('SpeechPlaybackQueueService', () => {
  let queue: SpeechPlaybackQueueService;
  let idle: Mock<() => void>;

  beforeEach(() => {
    vi.useFakeTimers();
    installAudio();
    queue = TestBed.inject(SpeechPlaybackQueueService);
    idle = vi.fn<() => void>();
    queue.onIdle(idle);
  });

  afterEach(() => {
    queue.stop();
    removeAudio();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  const context = (): FakeAudioContext => FakeAudioContext.instances[0];

  it('opens and resumes the context at once when it is primed, once', () => {
    expect(queue.prime()).toBe(true);
    expect(queue.prime()).toBe(true);

    expect(FakeAudioContext.instances).toHaveLength(1);
    expect(context().resume).toHaveBeenCalledTimes(1);
  });

  it('says false when the audio cannot be opened', () => {
    FakeAudioContext.failConstructor = true;

    expect(queue.prime()).toBe(false);
  });

  describe('primeRunning', () => {
    it('opens the context in the call itself and answers true once it really runs', async () => {
      const running = queue.primeRunning();

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(await running).toBe(true);
      expect(context().state).toBe('running');
    });

    it('answers false when the browser keeps the context suspended', async () => {
      FakeAudioContext.staySuspended = true;

      expect(await queue.primeRunning()).toBe(false);
    });

    it('answers false when the browser does not resume the context within the wait, clears its timer, and plays nothing later', async () => {
      FakeAudioContext.resumeHangs = true;
      const running = queue.primeRunning();

      await vi.advanceTimersByTimeAsync(AssistantSpeech.AUDIO_RESUME_WAIT_MS - 1);
      expect(vi.getTimerCount()).toBe(1);
      await vi.advanceTimersByTimeAsync(1);

      expect(await running).toBe(false);
      expect(vi.getTimerCount()).toBe(0);
      queue.stop();
      await queue.enqueue(wav());
      expect(context().sources).toEqual([]);
    });

    it('does not keep its timer when the context resumes at once', async () => {
      expect(await queue.primeRunning()).toBe(true);

      expect(vi.getTimerCount()).toBe(0);
    });

    it('answers false when the context cannot be opened', async () => {
      FakeAudioContext.failConstructor = true;

      expect(await queue.primeRunning()).toBe(false);
    });

    it('answers false when it was stopped while it waited', async () => {
      const running = queue.primeRunning();
      queue.stop();

      expect(await running).toBe(false);
    });
  });

  it('ignores a piece when it was never primed', async () => {
    await queue.enqueue(wav());

    expect(FakeAudioContext.instances).toEqual([]);
    expect(queue.playing()).toBe(false);
  });

  it('decodes and plays a piece, then reports idle when it ended', async () => {
    queue.prime();
    await queue.enqueue(wav());

    expect(context().decodeAudioData).toHaveBeenCalledTimes(1);
    expect(context().sources).toHaveLength(1);
    expect(context().sources[0].start).toHaveBeenCalledTimes(1);
    expect(queue.playing()).toBe(true);

    context().sources[0].onended?.();

    expect(queue.playing()).toBe(false);
    expect(idle).toHaveBeenCalledTimes(1);
  });

  it('plays in order with a gap and starts a waiting piece only after the first ended', async () => {
    queue.prime();
    await queue.enqueue(wav(1));
    await queue.enqueue(wav(2));

    expect(context().sources).toHaveLength(1);
    expect(queue.pending()).toBe(1);

    context().sources[0].onended?.();
    expect(context().sources).toHaveLength(1);
    expect(queue.playing()).toBe(true);
    vi.advanceTimersByTime(AssistantSpeech.SENTENCE_GAP_MS - 1);
    expect(context().sources).toHaveLength(1);
    vi.advanceTimersByTime(1);

    expect(context().sources).toHaveLength(2);
    expect(context().sources[1].start).toHaveBeenCalledTimes(1);
    expect(queue.pending()).toBe(0);
    expect(idle).not.toHaveBeenCalled();

    context().sources[1].onended?.();
    expect(idle).toHaveBeenCalledTimes(1);
  });

  it('stops at once: ends the source, drops what waits, closes the context and does not report idle', async () => {
    queue.prime();
    await queue.enqueue(wav(1));
    await queue.enqueue(wav(2));
    const [first] = context().sources;

    queue.stop();

    expect(first.stop).toHaveBeenCalled();
    expect(context().closed).toBe(true);
    expect(queue.playing()).toBe(false);
    expect(queue.pending()).toBe(0);
    first.onended?.();
    vi.advanceTimersByTime(1000);
    expect(context().sources).toHaveLength(1);
    expect(idle).not.toHaveBeenCalled();
  });

  it('ignores a piece after stop and a piece whose decoding ended after stop', async () => {
    queue.prime();
    const decoding = queue.enqueue(wav());
    queue.stop();
    await decoding;
    await queue.enqueue(wav());

    expect(context().sources).toHaveLength(0);
    expect(queue.playing()).toBe(false);
  });

  it('drops a piece that cannot be decoded, counts it and goes on with the next one', async () => {
    queue.prime();
    FakeAudioContext.failDecode = true;
    await queue.enqueue(wav());
    FakeAudioContext.failDecode = false;

    expect(queue.dropped()).toBe(1);
    expect(context().sources).toHaveLength(0);
    expect(idle).toHaveBeenCalledTimes(1);

    await queue.enqueue(wav());
    expect(context().sources).toHaveLength(1);
  });

  it('plays a piece that arrives late at once, without a gap', async () => {
    queue.prime();
    await queue.enqueue(wav());
    context().sources[0].onended?.();

    await queue.enqueue(wav());

    expect(context().sources).toHaveLength(2);
  });

  it('counts a piece that is still being decoded as pending', async () => {
    queue.prime();
    const decoding = queue.enqueue(wav());
    expect(queue.pending()).toBe(1);

    await decoding;

    expect(queue.pending()).toBe(0);
    expect(queue.playing()).toBe(true);
  });

  it('does not log anything', async () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    queue.prime();
    FakeAudioContext.failDecode = true;
    await queue.enqueue(wav());

    expect(error).not.toHaveBeenCalled();
    expect(warn).not.toHaveBeenCalled();
  });
});
