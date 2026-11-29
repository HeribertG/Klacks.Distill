// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Plays a recording through the Web Audio API (an audio element with a blob address would be blocked by the Content-Security-
 * Policy of the page, which has no media-src). play answers whether playback started and calls onEnded when it runs to its
 * end; stop and release end it at once and close the audio context. Nothing is kept after the playback.
 * @param recording - The samples to play
 * @param onEnded - Called when the playback ended on its own
 */
import { Injectable } from '@angular/core';
import { AUDIO_FIRST_CHANNEL, AUDIO_MONO_CHANNELS } from '../../domain/constants/speech.constants';
import { AudioRecording } from '../../domain/models/speech/audio-recording.interface';

@Injectable({ providedIn: 'root' })
export class AudioPlaybackService {
  private context: AudioContext | null = null;
  private source: AudioBufferSourceNode | null = null;

  async play(recording: AudioRecording, onEnded: () => void): Promise<boolean> {
    this.release();
    try {
      const context = new AudioContext();
      this.context = context;
      const buffer = context.createBuffer(AUDIO_MONO_CHANNELS, recording.samples.length, recording.sampleRate);
      buffer.copyToChannel(recording.samples, AUDIO_FIRST_CHANNEL);
      const source = context.createBufferSource();
      source.buffer = buffer;
      source.connect(context.destination);
      source.onended = () => {
        if (this.source !== source) return;
        this.release();
        onEnded();
      };
      this.source = source;
      await context.resume();
      if (this.source !== source) return true;
      source.start();
      return true;
    } catch {
      this.release();
      return false;
    }
  }

  stop(): void {
    this.release();
  }

  release(): void {
    if (this.source !== null) {
      this.source.onended = null;
      try {
        this.source.stop();
      } catch {
        this.source.disconnect();
      }
      this.source.disconnect();
    }
    this.source = null;
    if (this.context !== null) void this.context.close().catch(() => undefined);
    this.context = null;
  }
}
