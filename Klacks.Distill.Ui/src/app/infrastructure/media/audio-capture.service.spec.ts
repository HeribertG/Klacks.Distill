// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { FakeAudioContext, FakeMediaDevices, fakeStream, FakeStream, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { AudioCaptureService } from './audio-capture.service';

const VOICE = { echoCancellation: true, noiseSuppression: true, autoGainControl: false, advanced: [{ voiceIsolation: true }] };

const feed = (context: FakeAudioContext, values: number[]): void => {
  context.processor.onaudioprocess?.({ inputBuffer: { getChannelData: () => Float32Array.from(values) } });
};

describe('AudioCaptureService', () => {
  let capture: AudioCaptureService;
  let devices: FakeMediaDevices;
  let microphone: FakeStream;
  let levels: number[];
  let lost: number;
  const onLevel = (bars: number): void => {
    levels.push(bars);
  };
  const onLost = (): void => {
    lost++;
  };

  beforeEach(() => {
    devices = installAudio();
    microphone = fakeStream();
    devices.getUserMedia.mockResolvedValue(microphone.stream);
    levels = [];
    lost = 0;
    capture = TestBed.inject(AudioCaptureService);
  });

  afterEach(() => {
    removeAudio();
    TestBed.resetTestingModule();
  });

  it('asks for the microphone, opens a 16 kHz context, routes the blocks through a silent gain, and starts', async () => {
    expect(await capture.start(null, onLevel, onLost)).toBe('started');

    const [context] = FakeAudioContext.instances;
    expect(devices.getUserMedia).toHaveBeenCalledWith({ audio: VOICE });
    expect(context.sampleRate).toBe(16000);
    expect(context.resume).toHaveBeenCalled();
    expect(context.gainNode.gain?.value).toBe(0);
    expect(context.source.connect).toHaveBeenCalledWith(context.processor);
    expect(context.processor.connect).toHaveBeenCalledWith(context.gainNode);
    expect(context.gainNode.connect).toHaveBeenCalledWith(context.destination);
  });

  it('uses exactly the chosen microphone', async () => {
    await capture.start('usb', onLevel, onLost);

    expect(devices.getUserMedia).toHaveBeenCalledWith({ audio: { ...VOICE, deviceId: { exact: 'usb' } } });
  });

  it('hands each block to onBlock with its level and its length in milliseconds', async () => {
    const blocks: [number, number][] = [];
    await capture.start(null, onLevel, onLost, 30, (rms, blockMs) => blocks.push([rms, blockMs]));
    const [context] = FakeAudioContext.instances;

    feed(context, new Array<number>(1600).fill(0.5));

    expect(blocks).toEqual([[0.5, 100]]);
  });

  it('keeps only the newest blocks while rolling, and keepAll turns that into a normal recording that keeps them', async () => {
    await capture.start(null, onLevel, onLost, 0.2, null, true);
    const [context] = FakeAudioContext.instances;
    const tenth = (value: number): number[] => new Array<number>(1600).fill(value);

    feed(context, tenth(0.1));
    feed(context, tenth(0.2));
    feed(context, tenth(0.3));
    feed(context, tenth(0.4));
    capture.keepAll(1);
    feed(context, tenth(0.5));

    const samples = capture.stop()?.samples ?? new Float32Array();
    expect(samples.length).toBe(3 * 1600);
    expect(samples[0]).toBeCloseTo(0.3, 5);
    expect(samples[samples.length - 1]).toBeCloseTo(0.5, 5);
  });

  it('is busy while a start still waits for the microphone, and no longer once it is released', async () => {
    let answer: (stream: MediaStream) => void = () => undefined;
    devices.getUserMedia.mockImplementationOnce(() => new Promise<MediaStream>((resolve) => (answer = resolve)));

    const pending = capture.start(null, onLevel, onLost);
    expect(capture.busy()).toBe(true);
    expect(capture.session()).toBeNull();

    answer(microphone.stream);
    expect(await pending).toBe('started');
    expect(capture.busy()).toBe(true);
    capture.release();
    expect(capture.busy()).toBe(false);
  });

  it('names the open recording by its session, and none once it is released', async () => {
    expect(capture.session()).toBeNull();
    await capture.start(null, onLevel, onLost);
    const session = capture.session();

    expect(session).not.toBeNull();
    capture.release();
    expect(capture.session()).toBeNull();
  });

  it('collects the blocks, reports the level of each, and gives the samples at 16 kHz when stopped', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;

    feed(context, [0, 0, 0, 0]);
    feed(context, [0.25, -0.25, 0.25, -0.25]);
    const recording = capture.stop();

    expect(levels).toEqual([0, 10]);
    expect(recording?.sampleRate).toBe(16000);
    expect(Array.from(recording?.samples ?? [])).toEqual([0, 0, 0, 0, 0.25, -0.25, 0.25, -0.25]);
  });

  it('keeps at most five seconds by default and later blocks are dropped', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;
    const second = new Array<number>(16000).fill(0.1);

    for (let index = 0; index < 6; index++) feed(context, second);

    expect(capture.stop()?.samples.length).toBe(5 * 16000);
  });

  it('keeps as many seconds as the caller asks for', async () => {
    await capture.start(null, onLevel, onLost, 30);
    const [context] = FakeAudioContext.instances;
    const second = new Array<number>(16000).fill(0.1);

    for (let index = 0; index < 31; index++) feed(context, second);

    expect(capture.stop()?.samples.length).toBe(30 * 16000);
  });

  it('copies each block, because the browser reuses its buffer', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;
    const shared = new Float32Array([0.5, 0.5]);

    context.processor.onaudioprocess?.({ inputBuffer: { getChannelData: () => shared } });
    shared.fill(0);

    expect(Array.from(capture.stop()?.samples ?? [])).toEqual([0.5, 0.5]);
  });

  it('resamples to 16 kHz when the microphone does not allow that rate (Firefox): the first context is closed, the second runs at its own rate', async () => {
    FakeAudioContext.failSourceAtRate = 16000;

    expect(await capture.start(null, onLevel, onLost)).toBe('started');

    expect(FakeAudioContext.instances.map((context) => [context.sampleRate, context.closed])).toEqual([
      [16000, true],
      [48000, false],
    ]);
    feed(FakeAudioContext.instances[1], [0.3, 0.3, 0.3, 0.3, 0.3, 0.3]);
    const recording = capture.stop();
    expect(recording?.sampleRate).toBe(16000);
    expect(recording?.samples.length).toBe(2);
    expect(recording?.samples[0]).toBeCloseTo(0.3, 5);
  });

  it('gives nothing when no block came, and switches everything off', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;

    expect(capture.stop()).toBeNull();

    expect(microphone.stopped()).toBe(true);
    expect(context.closed).toBe(true);
    expect(context.processor.disconnect).toHaveBeenCalled();
    expect(context.source.disconnect).toHaveBeenCalled();
  });

  it('keeps at most five seconds, cuts the block that crosses the limit, and still reports the level of later blocks', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;
    const block = (size: number): number[] => Array.from({ length: size }, () => 0.25);

    feed(context, block(50000));
    feed(context, block(50000));
    feed(context, block(1000));

    expect(capture.stop()?.samples.length).toBe(80000);
    expect(levels).toEqual([10, 10, 10]);
  });

  it('counts the limit in samples of the context, so a 48 kHz fallback keeps five seconds of that rate', async () => {
    FakeAudioContext.failSourceAtRate = 16000;
    await capture.start(null, onLevel, onLost);

    feed(FakeAudioContext.instances[1], Array.from({ length: 300000 }, () => 0.25));

    expect(capture.stop()?.samples.length).toBe(80000);
  });

  it('calls onLost when the microphone ends on its own while recording', async () => {
    await capture.start(null, onLevel, onLost);

    microphone.end();

    expect(lost).toBe(1);
  });

  it('does not call onLost for a release or a stop it did itself, nor after a newer start', async () => {
    await capture.start(null, onLevel, onLost);
    capture.stop();
    microphone.end();

    const second = fakeStream();
    devices.getUserMedia.mockResolvedValueOnce(second.stream);
    await capture.start(null, onLevel, onLost);
    microphone.end();

    expect(lost).toBe(0);
    second.end();
    expect(lost).toBe(1);
  });

  it('drops the audio callback of the processor when released', async () => {
    await capture.start(null, onLevel, onLost);
    const [context] = FakeAudioContext.instances;

    capture.release();

    expect(context.processor.onaudioprocess).toBeNull();
  });

  it('keeps no samples after stop', async () => {
    await capture.start(null, onLevel, onLost);
    feed(FakeAudioContext.instances[0], [0.5]);
    capture.stop();

    expect(capture.stop()).toBeNull();
  });

  it.each([
    ['NotAllowedError', 'denied'],
    ['NotFoundError', 'no-device'],
    ['NotReadableError', 'failed'],
  ])('answers %s with %s and opens no audio context', async (name, expected) => {
    devices.getUserMedia.mockRejectedValue(new DOMException('x', name));

    expect(await capture.start(null, onLevel, onLost)).toBe(expected);

    expect(FakeAudioContext.instances).toEqual([]);
  });

  it('stops the microphone when the audio cannot be opened, and says failed', async () => {
    FakeAudioContext.failProcessor = true;

    expect(await capture.start(null, onLevel, onLost)).toBe('failed');

    expect(microphone.stopped()).toBe(true);
    expect(FakeAudioContext.instances.every((context) => context.closed)).toBe(true);
  });

  it('stops the microphone that arrives after release, while the permission was still being asked, and answers cancelled', async () => {
    let allow: (stream: MediaStream) => void = () => undefined;
    devices.getUserMedia.mockImplementation(() => new Promise<MediaStream>((resolve) => (allow = resolve)));

    const pending = capture.start(null, onLevel, onLost);
    capture.release();
    allow(microphone.stream);

    expect(await pending).toBe('cancelled');
    expect(microphone.stopped()).toBe(true);
    expect(FakeAudioContext.instances).toEqual([]);
  });

  it('answers cancelled and keeps no audio when released while the context starts', async () => {
    const pending = capture.start(null, onLevel, onLost);
    await Promise.resolve();
    await Promise.resolve();
    capture.release();

    expect(await pending).not.toBe('started');
    expect(microphone.stopped()).toBe(true);
  });

  it('cancels a start that is overtaken by a newer start', async () => {
    let allow: (stream: MediaStream) => void = () => undefined;
    devices.getUserMedia.mockImplementationOnce(() => new Promise<MediaStream>((resolve) => (allow = resolve)));
    const stale = fakeStream();

    const first = capture.start(null, onLevel, onLost);
    devices.getUserMedia.mockResolvedValueOnce(microphone.stream);
    const second = await capture.start(null, onLevel, onLost);
    allow(stale.stream);

    expect(second).toBe('started');
    expect(await first).toBe('cancelled');
    expect(stale.stopped()).toBe(true);
    expect(microphone.stopped()).toBe(false);
  });

  it('releases everything and may be released twice', async () => {
    await capture.start(null, onLevel, onLost);

    capture.release();
    capture.release();

    expect(microphone.stopped()).toBe(true);
    expect(FakeAudioContext.instances[0].closed).toBe(true);
    expect(capture.stop()).toBeNull();
  });
});
