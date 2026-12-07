// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, importProvidersFrom, TemplateRef, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { sessionExpiredInterceptor } from '../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../application/session/session.service';
import { WAIT } from '../../../application/polling/wait.token';
import { settle } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../toast/toast.service';
import { HEADER_SEARCH_ROUTE_DATA, MESSAGES_HEADER_SEARCH, NOTES_HEADER_SEARCH } from './header-search.constants';
import { HeaderComponent } from './header.component';
import { HeaderSlotService } from './header-slot.service';

describe('HeaderComponent', () => {
  let http: HttpTestingController;

  const create = () => {
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(HeaderComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
  });

  it('shows the Distill logo as a link to the dashboard, named "Distill – Overview" for screen readers', () => {
    const { host } = create();

    const logo = host.querySelector('a.product-logo');
    expect(logo?.getAttribute('href')).toBe('/dashboard');
    expect(logo?.getAttribute('role')).toBeNull();
    expect(logo?.getAttribute('aria-label')).toBe('Distill – Overview');
    expect(logo?.querySelector('app-icon-logo svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('shows "Overview" as the tooltip of the logo link', async () => {
    const { fixture, host } = create();
    const logo = host.querySelector('a.product-logo') as HTMLElement;

    logo.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.querySelector('ngb-tooltip-window')?.textContent?.trim()).toBe('Overview');
    logo.dispatchEvent(new Event('mouseleave'));
    fixture.detectChanges();
    document.querySelectorAll('ngb-tooltip-window').forEach((element) => element.remove());
  });

  it('shows the bell with the open notifications before the sign-out icon, and reads nothing itself', () => {
    const { host } = create();

    const actions = host.querySelector('.header-actions') as HTMLElement;
    expect(Array.from(actions.children).map((child) => child.tagName.toLowerCase() + (child.id ? '#' + child.id : ''))).toEqual([
      'app-notification-bell',
      'button#header-sign-out',
    ]);
    expect(actions.querySelector('#header-notifications')).not.toBeNull();
  });

  it('has no language, theme or password button: they live on the profile page; the sign-out stays', () => {
    const { host } = create();

    expect(host.querySelector('.language-switch')).toBeNull();
    expect(host.querySelector('#header-theme')).toBeNull();
    expect(host.querySelector('#header-change-password')).toBeNull();
    expect(host.querySelector('#header-sign-out')).not.toBeNull();
  });

  it('shows the sign-out as the icon of the sister product, named by its label for screen readers', () => {
    const { host } = create();
    const button = host.querySelector('#header-sign-out') as HTMLButtonElement;

    expect(button.getAttribute('aria-label')).toBe(TestBed.inject(TranslateService).instant('header.sign-out'));
    expect(button.querySelector('app-icon-sign-out svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(button.textContent?.trim()).toBe('');
  });

  describe('session actions', () => {
    const openWith = (result: Promise<unknown>) => {
      const configure = vi.fn();
      const open = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({
        componentInstance: { configure },
        result,
        dismiss: vi.fn(),
      } as unknown as NgbModalRef);
      return { open, configure };
    };

    const settle = async (fixture: ComponentFixture<HeaderComponent>): Promise<void> => {
      await fixture.whenStable();
      fixture.detectChanges();
    };

    const askSignOut = async (fixture: ComponentFixture<HeaderComponent>, host: HTMLElement, open: ReturnType<typeof openWith>['open']): Promise<void> => {
      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await vi.waitFor(() => expect(open).toHaveBeenCalled());
      await settle(fixture);
    };

    it('asks first, saying that every sign-in everywhere ends, then signs out and opens the sign-in page', async () => {
      const { fixture, host } = create();
      const { open, configure } = openWith(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      await askSignOut(fixture, host, open);

      expect(open.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'header.sign-out',
        message: TestBed.inject(TranslateService).instant('header.sign-out-question'),
        confirmKey: 'header.sign-out',
      });
      const request = http.expectOne({ method: 'POST', url: '/api/session/logout' });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(session.state()).toBe('SignedOut');
      expect(navigateByUrl).toHaveBeenCalledWith('/login');
    });

    it('does nothing when the question is cancelled', async () => {
      const { fixture, host } = create();
      const { open } = openWith(Promise.reject(new Error('dismissed')));

      await askSignOut(fixture, host, open);

      http.expectNone('/api/session/logout');
    });

    it('stays signed in and says so when the sign-out did not reach the API', async () => {
      const { fixture, host } = create();
      const { open } = openWith(Promise.resolve(true));
      const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
      const session = TestBed.inject(SessionService);
      session.state.set('SignedIn');

      await askSignOut(fixture, host, open);
      http.expectOne('/api/session/logout').error(new ProgressEvent('error'), { status: 0, statusText: '' });
      await settle(fixture);

      expect(showError).toHaveBeenCalledWith(TestBed.inject(TranslateService).instant('header.sign-out-failed'));
      expect(navigateByUrl).not.toHaveBeenCalled();
      expect(session.state()).toBe('SignedIn');
    });

    it('opens no question when the header ends before the dialog is loaded', async () => {
      const { fixture, host } = create();
      const { open } = openWith(Promise.resolve(true));

      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      fixture.destroy();
      await import('../../shared/confirm-dialog/confirm-dialog.component');
      await new Promise((resolve) => setTimeout(resolve));

      expect(open).not.toHaveBeenCalled();
      http.expectNone('/api/session/logout');
    });

    it('signs out only once while a sign-out runs', async () => {
      const { fixture, host } = create();
      const { open } = openWith(Promise.resolve(true));
      const button = host.querySelector('#header-sign-out') as HTMLButtonElement;

      await askSignOut(fixture, host, open);
      expect(button.disabled).toBe(true);
      button.click();
      await settle(fixture);

      const requests = http.match('/api/session/logout');
      expect(requests.length).toBe(1);
      requests[0].flush(null, { status: 204, statusText: 'No Content' });
    });
  });
});

describe('HeaderComponent with the real dialogs', () => {
  let fixture: ComponentFixture<HeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(SessionService).state.set('SignedIn');
    fixture = TestBed.createComponent(HeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      document.documentElement.removeAttribute('lang');
      document.documentElement.removeAttribute('data-theme');
    }
  });

  describe('the sign-out question', () => {
    it('is named by its title and closes when the header ends', async () => {
      await create();
      (host.querySelector('#header-sign-out') as HTMLButtonElement).click();
      await vi.waitFor(() => expect(modalIsOpen()).toBe(true));
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Sign out');
      expect(inModal('.modal-body').textContent).toContain('Other devices stay signed in');
      expect(inModal('.modal-body').textContent).not.toContain('every');

      fixture.destroy();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });
  });
});

@Component({ selector: 'app-page-stub', template: '' })
class PageStubComponent {}

@Component({
  selector: 'app-slot-source',
  template: `<ng-template #menu><span class="slot-content">Menu</span></ng-template>`,
})
class SlotSourceComponent {
  readonly menu = viewChild.required<TemplateRef<unknown>>('menu');
}

describe('HeaderComponent search', () => {
  let fixture: ComponentFixture<HeaderComponent>;
  let host: HTMLElement;
  let router: Router;
  let wait: ManualWait;

  const create = async (url: string): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'notes', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: NOTES_HEADER_SEARCH } },
          { path: 'messages', component: PageStubComponent, data: { [HEADER_SEARCH_ROUTE_DATA]: MESSAGES_HEADER_SEARCH } },
          { path: 'mailboxes', component: PageStubComponent },
        ]),
        englishTranslation(),
        { provide: WAIT, useValue: wait.wait },
      ],
    });
    useEnglish();
    router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(HeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const navigate = async (url: string): Promise<void> => {
    await router.navigateByUrl(url);
    await settle(fixture);
  };

  const landmark = (): HTMLElement | null => host.querySelector('[role="search"]');
  const input = (): HTMLInputElement => host.querySelector('#header-search') as HTMLInputElement;
  const type = (text: string): void => {
    input().value = text;
    input().dispatchEvent(new Event('input'));
  };
  const pressEnter = async (): Promise<void> => {
    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
  };

  afterEach(() => {
    document.documentElement.removeAttribute('lang');
  });

  it('shows the template of the page next to the search while the page gives one, and removes it again', async () => {
    await create("/notes");
    const source = TestBed.createComponent(SlotSourceComponent);
    source.detectChanges();
    const slot = TestBed.inject(HeaderSlotService);
    const header = (): HTMLElement => host.querySelector("header") as HTMLElement;
    expect(host.querySelector(".header-slot")).toBeNull();
    expect(header().classList.contains("app-header-with-slot")).toBe(false);

    slot.show(source.componentInstance.menu());
    await settle(fixture);

    expect(host.querySelector(".header-slot .slot-content")?.textContent).toBe("Menu");
    expect(header().classList.contains("app-header-with-slot")).toBe(true);
    expect(header().classList.contains("app-header-with-search")).toBe(true);
    expect(input()).not.toBeNull();

    slot.clear(source.componentInstance.menu());
    await settle(fixture);

    expect(host.querySelector(".header-slot")).toBeNull();
    expect(header().classList.contains("app-header-with-slot")).toBe(false);
    expect(input()).not.toBeNull();
  });

  it('puts a filler between the search and the page menu, so the search stays at the start and the menu at the end, only while the page gives a menu', async () => {
    await create('/notes');
    const source = TestBed.createComponent(SlotSourceComponent);
    source.detectChanges();
    const slot = TestBed.inject(HeaderSlotService);
    const header = (): HTMLElement => host.querySelector('header') as HTMLElement;
    const sheetText = (): string =>
      Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join('\n');
    const row = (): string[] => Array.from(host.querySelector('.header-search')?.children ?? []).map((child) => child.className);
    expect(row()).toEqual(['search-box']);
    expect(host.querySelector('.filler')).toBeNull();

    slot.show(source.componentInstance.menu());
    await settle(fixture);

    expect(row()).toEqual(['search-box', 'filler', 'header-slot']);
    expect(sheetText()).toMatch(/\.app-header-with-slot\[[^\]]*\]\s*\{[^}]*grid-template-columns:\s*max-content minmax\(0, 1fr\) max-content/);
    expect(sheetText()).toMatch(/\.search-box\[[^\]]*\]\s*\{[^}]*flex:\s*0 1 400px/);
    expect(sheetText()).toMatch(/\.header-slot\[[^\]]*\]\s*\{[^}]*flex:\s*0 0 260px/);
    expect(header().classList.contains('app-header-with-slot')).toBe(true);
    expect(host.querySelector('.search-box app-search-input')).not.toBeNull();
    expect(host.querySelector('.header-slot .slot-content')?.textContent).toBe('Menu');

    slot.clear(source.componentInstance.menu());
    await settle(fixture);

    expect(row()).toEqual(['search-box']);
  });

  it('is hidden on a page without search data, so it is neither shown nor in the tab order', async () => {
    await create('/mailboxes');

    expect(landmark()).toBeNull();
    expect(host.querySelector('input')).toBeNull();
  });

  it('searches the notes on the notes page, as a named search landmark', async () => {
    await create('/notes');

    expect(landmark()?.getAttribute('aria-label')).toBe('Search');
    expect(input().placeholder).toBe('Search notes: sender, subject or text');
    expect(input().getAttribute('aria-label')).toBe('Search notes: sender, subject or text');
    expect(input().getAttribute('maxlength')).toBe('100');
    expect(input().value).toBe('');
  });

  it('searches sender or subject on the messages page', async () => {
    await create('/messages');

    expect(input().placeholder).toBe('Search sender or subject');
  });

  it('shows the term of the address', async () => {
    await create('/notes?q=anna');

    expect(input().value).toBe('anna');
  });

  it('puts the trimmed term into the address after the debounce, and keeps the spaces typed so far', async () => {
    await create('/notes');

    type('anna ');
    await settle(fixture);
    expect(router.url).toBe('/notes');

    wait.elapse();
    await settle(fixture);

    expect(router.url).toBe('/notes?q=anna');
    expect(input().value).toBe('anna ');
  });

  it('puts only the first five words of six typed words into the address, and keeps all six in the field', async () => {
    await create('/notes');

    type('one two  three four five six');
    await pressEnter();

    expect(router.url).toBe('/notes?q=one%20two%20three%20four%20five');
    expect(input().value).toBe('one two  three four five six');
  });

  it('puts the term into the address at once on Enter and removes it when the field is emptied', async () => {
    await create('/messages?q=shop');

    type('club');
    await pressEnter();
    expect(router.url).toBe('/messages?q=club');

    type('   ');
    await pressEnter();
    expect(router.url).toBe('/messages');
  });

  it('replaces the history entry instead of adding one per search', async () => {
    await create('/notes');
    const navigate = vi.spyOn(router, 'navigate');

    type('anna');
    await pressEnter();

    expect(navigate.mock.calls[0][1]).toMatchObject({ replaceUrl: true, queryParamsHandling: 'merge' });
  });

  it('drops a term still waiting for its debounce when another page with a search opens', async () => {
    await create('/notes');

    type('bob');
    await navigate('/messages');

    expect(wait.pendingCount).toBe(0);
    expect(router.url).toBe('/messages');
    expect(input().value).toBe('');
    expect(input().placeholder).toBe('Search sender or subject');
  });

  it('follows the address when it changes from outside, and is cleared when another page opens', async () => {
    await create('/notes?q=anna');

    await navigate('/notes?q=bob');
    expect(input().value).toBe('bob');

    await navigate('/messages');
    expect(input().value).toBe('');
    expect(input().placeholder).toBe('Search sender or subject');

    type('shop');
    await pressEnter();
    await navigate('/notes');
    expect(input().value).toBe('');

    await navigate('/mailboxes');
    expect(landmark()).toBeNull();
  });
});