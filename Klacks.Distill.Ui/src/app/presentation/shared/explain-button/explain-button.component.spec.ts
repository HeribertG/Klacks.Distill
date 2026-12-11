// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantExplainService } from '../../../application/assistant/assistant-explain.service';
import { EXPLAIN_ASK_KEY, EXPLAIN_BUSY_KEY } from '../../../domain/constants/explain-topics.constants';
import { ExplainTopic } from '../../../domain/models/assistant/explain-topic.type';
import { ExplainButtonComponent } from './explain-button.component';

describe('ExplainButtonComponent', () => {
  let fixture: ComponentFixture<ExplainButtonComponent>;
  let service: AssistantExplainService;
  let asked: ExplainTopic[];

  const setup = (): void => {
    TestBed.configureTestingModule({ imports: [ExplainButtonComponent, TranslateModule.forRoot()] });
    service = TestBed.inject(AssistantExplainService);
    asked = [];
    service.questions.subscribe((topic) => asked.push(topic));
    fixture = TestBed.createComponent(ExplainButtonComponent);
    fixture.componentRef.setInput('topic', 'microsoft-app-id');
    fixture.detectChanges();
  };
  const host = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const button = (): HTMLButtonElement => host().querySelector('button') as HTMLButtonElement;

  afterEach(() => TestBed.resetTestingModule());

  it('keeps its place but is invisible while no assistant bar is there', () => {
    setup();

    expect(button()).not.toBeNull();
    expect(host().classList.contains('explain-unavailable')).toBe(true);
    button().click();
    expect(asked).toEqual([]);
  });

  it('asks the question of its topic with one click once the bar is there', () => {
    setup();
    service.attach(signal(false));
    fixture.detectChanges();

    expect(host().classList.contains('explain-unavailable')).toBe(false);
    expect(button().getAttribute('aria-label')).toBe(EXPLAIN_ASK_KEY);
    expect(button().getAttribute('title')).toBe(EXPLAIN_ASK_KEY);
    expect(button().type).toBe('button');
    button().click();

    expect(asked).toEqual(['microsoft-app-id']);
  });

  it('waits while the assistant answers: marked disabled with the reason as tooltip, a click does nothing', () => {
    setup();
    const running = signal(true);
    service.attach(running);
    fixture.detectChanges();

    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(button().disabled).toBe(false);
    expect(button().getAttribute('aria-label')).toBe(EXPLAIN_BUSY_KEY);
    button().click();
    expect(asked).toEqual([]);

    running.set(false);
    fixture.detectChanges();
    expect(button().getAttribute('aria-disabled')).toBeNull();
  });
});
