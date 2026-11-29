// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import type { Mock } from 'vitest';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { AudioPlaybackService } from './audio-playback.service';

const RECORDING: AudioRecording = { samples: new Float32Array([0.1, 0.2, 0.3]), sampleRate: 16000 };

describe('AudioPlaybackService', () => {
  let playback: AudioPlaybackService;
  let ended: Mock<() => void>;

  beforeEach(() => {
    installAudio();
    ended = vi.fn<() => void>();
    playback = TestBed.inject(AudioPlaybackService);
  });

  afterEach(() => {
    removeAudio();
    TestBed.resetTestingModule();
  });

  it('plays the samples through the Web Audio API at the rate of the recording, without any audio element', async () => {
    expect(await playback.play(RECORDING, ended)).toBe(true);

    const [context] = FakeAudioContext.instances;
    expect(context.createBuffer).toHaveBeenCalledWith(1, 3, 16000);
    expect(context.buffer.copyToChannel).toHaveBeenCalledWith(RECORDING.samples, 0);
    expect(context.bufferSource.connect).toHaveBeenCalledWith(context.destination);
    expect(context.bufferSource.start).toHaveBeenCalledTimes(1);
    expect(document.querySelector('audio')).toBeNull();
  });

  it('calls onEnded and closes the context when the playback ends by itself', async () => {
    await playback.play(RECORDING, ended);
    const [context] = FakeAudioContext.instances;

    context.bufferSource.onended?.();

    expect(ended).toHaveBeenCalledTimes(1);
    expect(context.closed).toBe(true);
  });

  it('stops at once and closes the context without calling onEnded', async () => {
    await playback.play(RECORDING, ended);
    const [context] = FakeAudioContext.instances;

    playback.stop();
    context.bufferSource.onended?.();

    expect(context.bufferSource.stop).toHaveBeenCalled();
    expect(context.closed).toBe(true);
    expect(ended).not.toHaveBeenCalled();
  });

  it('ends an earlier playback when a new one starts', async () => {
    await playback.play(RECORDING, ended);
    await playback.play(RECORDING, ended);

    expect(FakeAudioContext.instances.map((context) => context.closed)).toEqual([true, false]);
  });

  it('does not start when it was stopped while the context was still resuming', async () => {
    const pending = playback.play(RECORDING, ended);
    playback.stop();

    expect(await pending).toBe(true);
    expect(FakeAudioContext.instances[0].bufferSource.start).not.toHaveBeenCalled();
  });

  it('says false when the audio cannot be opened, and keeps nothing', async () => {
    FakeAudioContext.failConstructor = true;

    expect(await playback.play(RECORDING, ended)).toBe(false);

    expect(FakeAudioContext.instances).toEqual([]);
  });

  it('says false when the browser refuses to start the source, and closes the context', async () => {
    const attempt = playback.play(RECORDING, ended);
    FakeAudioContext.instances[0].bufferSource.start?.mockImplementation(() => {
      throw new Error('not allowed');
    });

    expect(await attempt).toBe(false);
    expect(FakeAudioContext.instances[0].closed).toBe(true);
  });

  it('can be stopped and released when nothing plays', () => {
    expect(() => {
      playback.stop();
      playback.release();
    }).not.toThrow();
  });
});
