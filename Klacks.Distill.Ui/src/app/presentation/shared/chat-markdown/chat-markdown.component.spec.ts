// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../../../testing/dom.testing';
import { ChatMarkdownComponent } from './chat-markdown.component';

const FOLDER = dirname(fileURLToPath(import.meta.url));

describe('ChatMarkdownComponent', () => {
  let fixture: ComponentFixture<ChatMarkdownComponent>;
  let host: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [ChatMarkdownComponent] });
    fixture = TestBed.createComponent(ChatMarkdownComponent);
    host = fixture.nativeElement as HTMLElement;
  });

  const show = async (text: string): Promise<void> => {
    fixture.componentRef.setInput('text', text);
    await settle(fixture);
  };
  const tags = (selector: string): string[] => Array.from(host.querySelectorAll(selector)).map((element) => element.textContent ?? '');

  it('shows bold, italic and inline code as elements and the text without its markers', async () => {
    await show('**Distill macht** kurze *Notizen* aus `Mails`.');

    expect(host.textContent).toBe('Distill macht kurze Notizen aus Mails.');
    expect(tags('strong')).toEqual(['Distill macht']);
    expect(tags('em')).toEqual(['Notizen']);
    expect(tags('code')).toEqual(['Mails']);
  });

  it('shows paragraphs, a heading as a bold line, and bulleted and numbered lists', async () => {
    await show('## Heute\nErste Zeile\nzweite Zeile\n\n- eins\n- **zwei**\n\n3. drei\n4. vier');

    expect(tags('p')).toEqual(['Heute', 'Erste Zeile\nzweite Zeile']);
    expect(host.querySelector('p.md-heading')?.textContent).toBe('Heute');
    expect(tags('ul > li')).toEqual(['eins', 'zwei']);
    expect(tags('ol > li')).toEqual(['drei', 'vier']);
    expect(host.querySelector('ol')?.getAttribute('start')).toBe('3');
    expect(host.textContent).toBe('HeuteErste Zeile\nzweite Zeileeinszweidreivier');
  });

  it('shows a code block as literal text', async () => {
    await show('```\n<b>**x**</b>\n```');

    expect(tags('pre')).toEqual(['<b>**x**</b>']);
    expect(host.querySelector('b')).toBeNull();
  });

  it('never turns HTML, scripts, images or links of an answer into elements', async () => {
    const attack = [
      '<script>alert(1)</script>',
      '<img src=x onerror=alert(2)>',
      '**<img src=x onerror=alert(3)>**',
      '[click](javascript:alert(4))',
      '![pic](https://evil.test/x.png)',
      '<a href="https://evil.test">y</a>',
      '- <svg onload=alert(5)>',
    ].join('\n\n');
    await show(attack);

    expect(host.querySelector('script, img, a, svg, iframe, [onerror], [onload], [href], [src]')).toBeNull();
    expect(host.textContent).toContain('<script>alert(1)</script>');
    expect(host.textContent).toContain('click');
    expect(host.textContent).not.toContain('javascript:');
    expect(host.textContent).not.toContain('evil.test/x.png');
  });

  it('grows in place while an answer streams in and shows an unclosed marker as text until it closes', async () => {
    const answer = '**Distill macht** Notizen.\n\n- eins\n- zwei';
    await show('**Distill');
    expect(host.textContent).toBe('**Distill');
    expect(host.querySelector('strong')).toBeNull();
    for (let length = 1; length <= answer.length; length++) {
      await show(answer.slice(0, length));
    }

    expect(host.textContent).toBe('Distill macht Notizen.einszwei');
    expect(tags('strong')).toEqual(['Distill macht']);
  });

  it('shows nothing for an empty text', async () => {
    await show('');

    expect(host.textContent).toBe('');
  });

  it('has no innerHTML binding, no sanitizer bypass and no link or image in its template', () => {
    const template = readFileSync(join(FOLDER, 'chat-markdown.component.html'), 'utf8');
    const component = readFileSync(join(FOLDER, 'chat-markdown.component.ts'), 'utf8');

    expect(template).not.toMatch(/innerHTML|outerHTML|bypassSecurityTrust|<a[\s>]|<img|\[href\]|\[src\]/);
    expect(component).not.toMatch(/innerHTML|outerHTML|bypassSecurityTrust|DomSanitizer|Renderer2/);
  });
});
