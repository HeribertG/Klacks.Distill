// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ExplainTopic } from '../../domain/models/assistant/explain-topic.type';
import { AssistantExplainService } from './assistant-explain.service';

describe('AssistantExplainService', () => {
  let service: AssistantExplainService;
  let asked: ExplainTopic[];

  beforeEach(() => {
    service = TestBed.inject(AssistantExplainService);
    asked = [];
    service.questions.subscribe((topic) => asked.push(topic));
  });

  afterEach(() => TestBed.resetTestingModule());

  it('is not available and drops a question while no bar is attached', () => {
    expect(service.available()).toBe(false);
    expect(service.ask('microsoft-app-id')).toBe(false);
    expect(asked).toEqual([]);
  });

  it('hands the topic to the attached bar while no turn runs', () => {
    service.attach(signal(false));

    expect(service.available()).toBe(true);
    expect(service.ask('microsoft-app-id')).toBe(true);
    expect(asked).toEqual(['microsoft-app-id']);
  });

  it('waits while the attached bar runs a turn and follows its state', () => {
    const running = signal(true);
    service.attach(running);

    expect(service.busy()).toBe(true);
    expect(service.ask('vault')).toBe(false);

    running.set(false);
    expect(service.busy()).toBe(false);
    expect(service.ask('vault')).toBe(true);
    expect(asked).toEqual(['vault']);
  });

  it('stays with a newer bar when an older one detaches late', () => {
    const older = signal(false);
    service.attach(older);
    service.attach(signal(false));
    service.detach(older);

    expect(service.available()).toBe(true);
  });

  it('is no longer available after the bar detached', () => {
    const running = signal(false);
    service.attach(running);
    service.detach(running);

    expect(service.available()).toBe(false);
    expect(service.busy()).toBe(false);
    expect(service.ask('passes')).toBe(false);
  });
});
