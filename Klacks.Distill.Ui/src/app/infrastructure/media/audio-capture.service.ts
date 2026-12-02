// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Records the microphone as mono samples. start asks for the microphone (the chosen one or the system default), asks the
 * browser for a 16 kHz audio context and, when the microphone does not allow that rate (Firefox), opens the context at the
 * default rate instead; the blocks come from a ScriptProcessorNode (an AudioWorklet would need a separate script file, and the
 * page may load scripts from its own origin only), each block also reports its level as a number of lit meter bars. At most
 * the asked number of seconds (five when none is given) of samples are kept; later blocks are dropped. A rolling start keeps
 * only the newest seconds instead (the oldest blocks are dropped; the microphone listens over a spoken reply), and keepAll turns
 * it into a normal recording of the given length that keeps what was heard so far. Each block also goes to onBlock with its
 * level and its length in milliseconds (the voice activity of the caller). When the microphone vanishes while recording (unplugged, or the
 * permission is revoked) the track ends and onLost is called once. stop ends the recording and gives the samples resampled to
 * 16 kHz (null when nothing was recorded). release drops everything at once (tracks, nodes, context, samples), also while the
 * microphone permission is still being asked: the stream that arrives afterwards is stopped and start answers "cancelled".
 * Nothing is kept after stop or release. session names the open recording (a signal, null while none is open), so a caller
 * can tell whether the microphone is still its own; busy is also true while a start still waits for the microphone.
 * @param deviceId - The id of the chosen microphone; null for the system default
 * @param onLevel - Called with the number of lit meter bars for every block
 * @param onLost - Called once when the microphone ends on its own while the recording runs
 * @param maxSeconds - How many seconds of samples are kept; five for the profile test, 30 for the assistant bar
 * @param onBlock - Called with the level (root mean square) and the length in milliseconds of every block; null for none
 * @param rolling - Keep only the newest maxSeconds instead of the first ones
 */
import { Injectable, signal } from '@angular/core';
import { MILLISECONDS_PER_SECOND } from '../../domain/constants/time.constants';
import { AUDIO_FIRST_CHANNEL, AUDIO_MONO_CHANNELS, SPEECH_RECORDING_SECONDS, SpeechLimits } from '../../domain/constants/speech.constants';
import { litBarCount, rmsOf } from '../../domain/helpers/audio-level.helper';
import { concatSamples, resampleLinear } from '../../domain/helpers/audio-samples.helper';
import { microphoneFailureOf } from '../../domain/helpers/microphone-failure.helper';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';
import { CaptureStart } from '../../domain/models/speech/capture-start.type';
import { audioConstraints, stopTracks } from './audio-constraints.helper';

const SILENT_GAIN = 0;

@Injectable({ providedIn: 'root' })
export class AudioCaptureService {
  private generation = 0;
  private stream: MediaStream | null = null;
  private context: AudioContext | null = null;
  private nodes: AudioNode[] = [];
  private processor: ScriptProcessorNode | null = null;
  private chunks: Float32Array[] = [];
  private collected = 0;
  private limit = 0;
  private rolling = false;
  private starting = false;
  private readonly sessionValue = signal<number | null>(null);

  readonly session = this.sessionValue.asReadonly();

  async start(
    deviceId: string | null,
    onLevel: (litBars: number) => void,
    onLost: () => void,
    maxSeconds: number = SPEECH_RECORDING_SECONDS,
    onBlock: ((rms: number, blockMs: number) => void) | null = null,
    rolling = false,
  ): Promise<CaptureStart> {
    this.release();
    this.rolling = rolling;
    const run = this.generation;
    this.starting = true;
    try {
      return await this.acquire(run, deviceId, onLevel, onLost, maxSeconds, onBlock);
    } finally {
      if (run === this.generation) this.starting = false;
    }
  }

  busy(): boolean {
    return this.stream !== null || this.starting;
  }

  keepAll(maxSeconds: number): void {
    this.rolling = false;
    if (this.context !== null) this.limit = Math.round(this.context.sampleRate * maxSeconds);
  }

  private async acquire(
    run: number,
    deviceId: string | null,
    onLevel: (litBars: number) => void,
    onLost: () => void,
    maxSeconds: number,
    onBlock: ((rms: number, blockMs: number) => void) | null,
  ): Promise<CaptureStart> {
    let stream: MediaStream;
    try {
      stream = await globalThis.navigator.mediaDevices.getUserMedia(audioConstraints(deviceId));
    } catch (error) {
      return microphoneFailureOf(error);
    }
    if (run !== this.generation) {
      stopTracks(stream);
      return 'cancelled';
    }
    this.stream = stream;
    this.sessionValue.set(run);
    this.watch(stream, run, onLost);
    try {
      await this.open(stream, run, maxSeconds, (block, sampleRate) => {
        const rms = rmsOf(block);
        onLevel(litBarCount(rms, SpeechLimits.LEVEL_BAR_COUNT, SpeechLimits.LEVEL_GAIN));
        onBlock?.(rms, (block.length / sampleRate) * MILLISECONDS_PER_SECOND);
      });
    } catch (error) {
      if (run !== this.generation) return 'cancelled';
      this.release();
      return microphoneFailureOf(error);
    }
    if (run !== this.generation) {
      this.release();
      return 'cancelled';
    }
    return 'started';
  }

  stop(): AudioRecording | null {
    const sampleRate = this.context?.sampleRate ?? 0;
    const samples = concatSamples(this.chunks);
    this.release();
    if (samples.length === 0 || sampleRate <= 0) return null;
    return { samples: resampleLinear(samples, sampleRate, SpeechLimits.TARGET_SAMPLE_RATE), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE };
  }

  release(): void {
    this.generation++;
    if (this.processor !== null) this.processor.onaudioprocess = null;
    this.processor = null;
    this.nodes.forEach((node) => node.disconnect());
    this.nodes = [];
    if (this.context !== null) void this.context.close().catch(() => undefined);
    this.context = null;
    if (this.stream !== null) {
      this.stream.getTracks().forEach((track) => (track.onended = null));
      stopTracks(this.stream);
    }
    this.stream = null;
    this.chunks = [];
    this.collected = 0;
    this.limit = 0;
    this.rolling = false;
    this.starting = false;
    this.sessionValue.set(null);
  }

  private watch(stream: MediaStream, run: number, onLost: () => void): void {
    stream.getTracks().forEach((track) => {
      track.onended = () => {
        if (run === this.generation) onLost();
      };
    });
  }

  private async open(
    stream: MediaStream,
    run: number,
    maxSeconds: number,
    onSamples: (block: Float32Array, sampleRate: number) => void,
  ): Promise<void> {
    const { context, source } = this.connect(stream);
    this.context = context;
    await context.resume();
    if (run !== this.generation) return;
    const processor = context.createScriptProcessor(SpeechLimits.CAPTURE_BUFFER_SAMPLES, AUDIO_MONO_CHANNELS, AUDIO_MONO_CHANNELS);
    this.limit = Math.round(context.sampleRate * maxSeconds);
    processor.onaudioprocess = (event: AudioProcessingEvent) => {
      const block = event.inputBuffer.getChannelData(AUDIO_FIRST_CHANNEL);
      this.collect(block);
      onSamples(block, context.sampleRate);
    };
    const silence = context.createGain();
    silence.gain.value = SILENT_GAIN;
    source.connect(processor);
    processor.connect(silence);
    silence.connect(context.destination);
    this.processor = processor;
    this.nodes = [source, processor, silence];
  }

  private collect(block: Float32Array): void {
    if (this.rolling) {
      this.chunks.push(new Float32Array(block));
      this.collected += block.length;
      while (this.chunks.length > 1 && this.collected - this.chunks[0].length >= this.limit) this.collected -= this.chunks.shift()?.length ?? 0;
      return;
    }
    const room = this.limit - this.collected;
    if (room <= 0) return;
    const part = block.length > room ? block.subarray(0, room) : block;
    this.chunks.push(new Float32Array(part));
    this.collected += part.length;
  }

  private connect(stream: MediaStream): { context: AudioContext; source: MediaStreamAudioSourceNode } {
    let context: AudioContext | null = null;
    try {
      context = new AudioContext({ sampleRate: SpeechLimits.TARGET_SAMPLE_RATE });
      return { context, source: context.createMediaStreamSource(stream) };
    } catch {
      if (context !== null) void context.close().catch(() => undefined);
      const fallback = new AudioContext();
      return { context: fallback, source: fallback.createMediaStreamSource(stream) };
    }
  }
}
