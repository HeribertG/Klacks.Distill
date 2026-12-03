// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test doubles for the browser audio of the speech specs (jsdom has no Web Audio and no microphone): a fake AudioContext
 * that records what the code under test creates and closes, with the sample rate it was asked for (or 48000), a processor
 * node the spec can feed with blocks, a media stream whose tracks can be checked for being stopped, and a stub of
 * navigator.mediaDevices with the globals installed and removed again.
 * @param FakeAudioContext - The replacement of the AudioContext class
 * @param fakeStream - A media stream with one track that remembers that it was stopped and can end on its own
 * @param installAudio - Puts the fake AudioContext and a mediaDevices stub in place; returns the stub
 * @param removeAudio - Takes them away again
 */
import type { Mock } from 'vitest';

export const DEFAULT_FAKE_RATE = 48000;

export interface FakeNode {
  connect: Mock;
  disconnect: Mock;
  onended?: (() => void) | null;
  onaudioprocess?: ((event: unknown) => void) | null;
  gain?: { value: number };
  buffer?: unknown;
  start?: Mock;
  stop?: Mock;
}

const node = (): FakeNode => ({ connect: vi.fn(), disconnect: vi.fn() });

export class FakeAudioContext {
  static instances: FakeAudioContext[] = [];
  static rejectRates: number[] = [];
  static failSourceAtRate: number | null = null;
  static failProcessor = false;
  static failConstructor = false;
  static failDecode = false;
  static staySuspended = false;
  static resumeHangs = false;

  readonly sampleRate: number;
  readonly destination = {};
  closed = false;
  state: 'running' | 'suspended' | 'closed' = 'suspended';
  readonly source = node();
  readonly processor = node();
  readonly gainNode: FakeNode = { ...node(), gain: { value: 1 } };
  readonly bufferSource: FakeNode = { ...node(), start: vi.fn(), stop: vi.fn() };
  readonly sources: FakeNode[] = [];
  readonly decoded: unknown[] = [];
  readonly buffer = { copyToChannel: vi.fn() };
  readonly resume = vi.fn(async () => {
    if (FakeAudioContext.resumeHangs) return new Promise<void>(() => undefined);
    if (!FakeAudioContext.staySuspended) this.state = 'running';
  });
  readonly close = vi.fn(async () => {
    this.closed = true;
    this.state = 'closed';
  });
  readonly decodeAudioData = vi.fn(async (data: ArrayBuffer) => {
    if (FakeAudioContext.failDecode) throw new DOMException('bad audio', 'EncodingError');
    const decoded = { duration: 1, length: data.byteLength };
    this.decoded.push(decoded);
    return decoded;
  });
  readonly createBuffer = vi.fn((_channels: number, length: number, sampleRate: number) => Object.assign(this.buffer, { length, sampleRate }));

  constructor(options?: { sampleRate?: number }) {
    if (FakeAudioContext.failConstructor) throw new Error('no audio');
    this.sampleRate = options?.sampleRate ?? DEFAULT_FAKE_RATE;
    FakeAudioContext.instances.push(this);
  }

  createMediaStreamSource(): FakeNode {
    if (FakeAudioContext.failSourceAtRate === this.sampleRate) throw new DOMException('rate', 'NotSupportedError');
    return this.source;
  }

  createScriptProcessor(): FakeNode {
    if (FakeAudioContext.failProcessor) throw new Error('no processor');
    return this.processor;
  }

  createGain(): FakeNode {
    return this.gainNode;
  }

  createBufferSource(): FakeNode {
    const source = this.sources.length === 0 ? this.bufferSource : { ...node(), start: vi.fn(), stop: vi.fn() };
    this.sources.push(source);
    return source;
  }

  static reset(): void {
    FakeAudioContext.instances = [];
    FakeAudioContext.failSourceAtRate = null;
    FakeAudioContext.failProcessor = false;
    FakeAudioContext.failConstructor = false;
    FakeAudioContext.failDecode = false;
    FakeAudioContext.staySuspended = false;
    FakeAudioContext.resumeHangs = false;
  }
}

export interface FakeStream {
  stream: MediaStream;
  stopped: () => boolean;
  end: () => void;
}

export const fakeStream = (): FakeStream => {
  let stopped = false;
  const track: { stop: () => void; onended: (() => void) | null } = {
    stop: () => {
      stopped = true;
    },
    onended: null,
  };
  return {
    stream: { getTracks: () => [track] } as unknown as MediaStream,
    stopped: () => stopped,
    end: () => track.onended?.(),
  };
};

export interface FakeMediaDevices {
  getUserMedia: Mock<(constraints: MediaStreamConstraints) => Promise<MediaStream>>;
  enumerateDevices: Mock<() => Promise<MediaDeviceInfo[]>>;
}

export const installAudio = (): FakeMediaDevices => {
  FakeAudioContext.reset();
  const mediaDevices: FakeMediaDevices = {
    getUserMedia: vi.fn<(constraints: MediaStreamConstraints) => Promise<MediaStream>>(),
    enumerateDevices: vi.fn<() => Promise<MediaDeviceInfo[]>>(),
  };
  vi.stubGlobal('AudioContext', FakeAudioContext);
  Object.defineProperty(globalThis.navigator, 'mediaDevices', { value: mediaDevices, configurable: true });
  return mediaDevices;
};

export const removeAudio = (): void => {
  vi.unstubAllGlobals();
  Reflect.deleteProperty(globalThis.navigator, 'mediaDevices');
};
