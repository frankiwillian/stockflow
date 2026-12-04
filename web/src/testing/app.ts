import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatIconRegistry } from '@angular/material/icon';
import { DomSanitizer } from '@angular/platform-browser';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app/app.routes';
import { LOAD_PAGE, SESSION_LOCK } from '../app/auth/browser';
import { sessionInterceptor } from '../app/auth/session-interceptor';
import { Role } from '../app/auth/session-store';
import { registerIcons } from '../app/icons';
import { provideBrazil } from '../app/locale';
import { expectCall, save, settle, sharedLock, tokens } from './auth';

/** The whole app before each test, with a fake Api, and what a person does in it. */
export function testApp() {
  let page: RouterTestingHarness;
  const loadPage = vi.fn();

  beforeEach(() => {
    localStorage.clear();
    loadPage.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideBrazil(),
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        { provide: SESSION_LOCK, useValue: sharedLock() },
        { provide: LOAD_PAGE, useValue: loadPage },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    registerIcons(TestBed.inject(MatIconRegistry), TestBed.inject(DomSanitizer));
  });

  const api = () => TestBed.inject(HttpTestingController);
  const root = () => page.fixture.nativeElement as HTMLElement;

  /** Not whenStable: it would wait for the calls that the test still has to answer. */
  async function show(): Promise<void> {
    for (let i = 0; i < 3; i++) {
      await settle();
      TestBed.tick();
    }
  }

  async function open(url: string): Promise<void> {
    page = await RouterTestingHarness.create(url);
    await show();
  }

  function find<T extends Element>(selector: string, text: string): T {
    const found = [...root().querySelectorAll<T>(selector)].find(
      (candidate) => candidate.textContent?.replace(/\s+/g, ' ').trim() === text,
    );
    expect(found, text).toBeDefined();
    return found!;
  }

  return {
    api,
    loadPage,
    open,
    root,
    show,
    url: () => TestBed.inject(Router).url,
    title: () => root().querySelector('main h1')?.textContent?.trim(),
    text: () => root().querySelector('main')?.textContent?.replace(/\s+/g, ' ') ?? '',
    rows: () =>
      [...root().querySelectorAll('tbody tr')].map((row) =>
        [...row.querySelectorAll('td')].map((td) => td.textContent?.replace(/\s+/g, ' ').trim()),
      ),
    click: (text: string) => find<HTMLButtonElement>('button', text).click(),
    follow: (text: string) => find<HTMLAnchorElement>('a', text).click(),
    has: (selector: string, text: string) =>
      [...root().querySelectorAll(selector)].some((found) => found.textContent?.trim() === text),

    type(name: string, value: string): void {
      const input = root().querySelector<HTMLInputElement>(`[formControlName=${name}]`)!;
      input.value = value;
      input.dispatchEvent(new Event(input.tagName === 'SELECT' ? 'change' : 'input'));
    },

    /** Answers the question on the screen, and gives its text. */
    async dialog(button: string): Promise<string> {
      await show();
      const open = document.querySelector('mat-dialog-container');
      const asked = open?.textContent?.replace(/\s+/g, ' ') ?? '';
      const choice = [...(open?.querySelectorAll('button') ?? [])].find(
        (candidate) => candidate.textContent?.trim() === button,
      );
      expect(choice, button).toBeDefined();
      choice!.click();
      await show();
      return asked;
    },

    /** Opens the page as somebody that already entered, with a good token. */
    async openAs(role: Role, url: string): Promise<void> {
      save('pessoa', role);
      await open(url);
      (await expectCall(api(), '/api/auth/refresh')).flush(tokens('1', 'pessoa', role));
      await show();
    },

    async answer(url: string, body: object, method = 'GET'): Promise<unknown> {
      await show();
      const call = api().expectOne(
        (request) => request.urlWithParams === url && request.method === method,
      );
      call.flush(body);
      await show();
      return call.request.body;
    },

    async fail(
      url: string,
      status: number,
      problem?: string | object,
      method = 'GET',
    ): Promise<void> {
      await show();
      const call = api().expectOne(
        (request) => request.urlWithParams === url && request.method === method,
      );
      if (status) {
        call.flush(typeof problem === 'string' ? { code: problem } : (problem ?? null), {
          status,
          statusText: 'No',
        });
      } else {
        call.error(new ProgressEvent('error'));
      }
      await show();
    },
  };
}
