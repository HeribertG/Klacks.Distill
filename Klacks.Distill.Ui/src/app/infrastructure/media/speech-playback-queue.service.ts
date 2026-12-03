// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Plays spoken pieces one after the other through the Web Audio API (an audio element with a blob address would be blocked by
 * the Content-Security-Policy of the page, which has no media-src). prime opens and resumes the audio context and must be
 * called synchronously inside the click or key handler of the owner (the autoplay policy of the browser); primeRunning does the same
 * and then waits at most AUDIO_RESUME_WAIT_MS for the context to really run (false when the browser keeps it suspended or has not
 * resumed it by then, so a late resume can never start speech minutes later; the caller then stops the queue); enqueue decodes the
 * WAV bytes of one piece and plays it when nothing plays, or after the pieces before it with a short gap; a piece that cannot
 * be decoded is dropped and counted, never printed. stop ends everything at once, closes the context and ignores any piece
 * that is still being decoded; enqueue without a primed context does nothing. onIdle sets the one function that is called each
 * time the queue ran empty on its own (not after stop). Nothing is kept after stop.
 * @param playing - A piece is playing or the gap before the next one runs
 * @param pending - Number of pieces that wait for their turn or are being decoded
 * @param dropped - Number of pieces that could not be decoded since the last prime
 * @param wav - The bytes of one WAV file
 * @param handler - Called when the last piece ended and nothing else is waiting or being decoded
 */
import { Injectable, signal } from '@angular/core';
import { AssistantSpeech } from '../../domain/constants/assistant-speech.constants';

@Injectable({ providedIn: 'root' })
export class SpeechPlaybackQueueService {
  readonly playing = signal(false);
  readonly pending = signal(0);
  readonly dropped = signal(0);

  private context: AudioContext | null = null;
  private generation = 0;
  private queue: AudioBuffer[] = [];
  private source: AudioBufferSourceNode | null = null;
  private gapTimer: ReturnType<typeof setTimeout> | null = null;
  private decoding = 0;
  private idleHandler: (() => void) | null = null;

  onIdle(handler: (() => void) | null): void {
    this.idleHandler = handler;
  }

  prime(): boolean {
    if (this.context !== null) return true;
    try {
      const context = new AudioContext();
      this.context = context;
      this.dropped.set(0);
      void context.resume().catch(() => undefined);
      return true;
    } catch {
      this.context = null;
      return false;
    }
  }

  async primeRunning(): Promise<boolean> {
    if (!this.prime()) return false;
    const context = this.context;
    if (context === null) return false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    try {
      const resumed = await Promise.race([
        context.resume().then(
          () => true,
          () => false,
        ),
        new Promise<boolean>((resolve) => {
          timer = setTimeout(() => resolve(false), AssistantSpeech.AUDIO_RESUME_WAIT_MS);
        }),
      ]);
      return resumed && this.context === context && context.state === 'running';
    } finally {
      clearTimeout(timer);
    }
  }

  async enqueue(wav: ArrayBuffer): Promise<void> {
    const context = this.context;
    if (context === null) return;
    const run = this.generation;
    this.decoding++;
    this.syncPending();
    let buffer: AudioBuffer;
    try {
      buffer = await context.decodeAudioData(wav);
    } catch {
      if (run !== this.generation) return;
      this.decoding--;
      this.syncPending();
      this.dropped.update((count) => count + 1);
      this.finishIfIdle();
      return;
    }
    if (run !== this.generation) return;
    this.decoding--;
    this.queue.push(buffer);
    this.syncPending();
    if (this.source === null && this.gapTimer === null) this.playNext(context);
  }

  stop(): void {
    this.generation++;
    this.clearGap();
    this.endSource();
    this.queue = [];
    this.decoding = 0;
    this.syncPending();
    this.playing.set(false);
    if (this.context !== null) void this.context.close().catch(() => undefined);
    this.context = null;
  }

  private playNext(context: AudioContext): void {
    const buffer = this.queue.shift();
    this.syncPending();
    if (buffer === undefined) {
      this.playing.set(false);
      this.finishIfIdle();
      return;
    }
    try {
      const source = context.createBufferSource();
      source.buffer = buffer;
      source.connect(context.destination);
      source.onended = () => this.onEnded(context, source);
      this.source = source;
      this.playing.set(true);
      source.start();
    } catch {
      this.endSource();
      this.dropped.update((count) => count + 1);
      this.playNext(context);
    }
  }

  private onEnded(context: AudioContext, source: AudioBufferSourceNode): void {
    if (this.source !== source) return;
    this.endSource();
    if (this.queue.length === 0) {
      this.playing.set(false);
      this.finishIfIdle();
      return;
    }
    this.gapTimer = setTimeout(() => {
      this.gapTimer = null;
      this.playNext(context);
    }, AssistantSpeech.SENTENCE_GAP_MS);
  }

  private syncPending(): void {
    this.pending.set(this.queue.length + this.decoding);
  }

  private finishIfIdle(): void {
    if (this.source === null && this.gapTimer === null && this.queue.length === 0 && this.decoding === 0) this.idleHandler?.();
  }

  private endSource(): void {
    if (this.source === null) return;
    const source = this.source;
    this.source = null;
    source.onended = null;
    try {
      source.stop();
    } catch {
      source.disconnect();
    }
    source.disconnect();
  }

  private clearGap(): void {
    if (this.gapTimer !== null) clearTimeout(this.gapTimer);
    this.gapTimer = null;
  }
}
