import { Location } from '@angular/common';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatIconRegistry } from '@angular/material/icon';
import { DomSanitizer } from '@angular/platform-browser';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { expectCall, refuse, save, saved, settle, sharedLock, tokens } from '../testing/auth';
import { routes } from './app.routes';
import { LOAD_PAGE, SESSION_LOCK } from './auth/browser';
import { sessionInterceptor } from './auth/session-interceptor';
import { Role } from './auth/session-store';
import { registerIcons } from './icons';

describe('App', () => {
  let api: HttpTestingController;
  let page: RouterTestingHarness;
  const loadPage = vi.fn();

  beforeEach(() => {
    localStorage.clear();
    loadPage.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        { provide: SESSION_LOCK, useValue: sharedLock() },
        { provide: LOAD_PAGE, useValue: loadPage },
      ],
    });
    registerIcons(TestBed.inject(MatIconRegistry), TestBed.inject(DomSanitizer));
    api = TestBed.inject(HttpTestingController);
  });

  async function open(url: string): Promise<void> {
    page = await RouterTestingHarness.create(url);
    await page.fixture.whenStable();
  }

  const url = () => TestBed.inject(Router).url;
  const root = () => page.fixture.nativeElement as HTMLElement;
  const title = () => root().querySelector('main h1')?.textContent?.trim();
  const menu = () =>
    [...root().querySelectorAll('mat-nav-list a')].map((a) => a.getAttribute('href')?.slice(1));

  function type(name: string, value: string): void {
    const input = root().querySelector<HTMLInputElement>(`[formControlName=${name}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function click(text: string): void {
    const button = [...root().querySelectorAll('button')].find(
      (candidate) => candidate.textContent?.trim() === text,
    );
    expect(button, text).toBeDefined();
    button!.click();
  }

  async function showResult(): Promise<void> {
    await settle();
    await page.fixture.whenStable();
  }

  describe('login', () => {
    it('opens the page that the person wanted', async () => {
      await open('/produtos');
      expect(url()).toBe('/entrar?voltar=%2Fprodutos');

      type('userName', 'gestor');
      type('password', 'secret');
      click('Entrar');
      const call = await expectCall(api, '/api/auth/login');
      expect(call.request.body).toEqual({ userName: 'gestor', password: 'secret' });
      call.flush(tokens('1'));
      await showResult();

      await vi.waitFor(() => expect(url()).toBe('/produtos'));
    });

    it('shows in the address the page that the role cannot open', async () => {
      await open('/painel');
      type('userName', 'operador');
      type('password', 'secret');
      click('Entrar');
      (await expectCall(api, '/api/auth/login')).flush(tokens('1', 'operador', 'Operator'));
      await showResult();

      await vi.waitFor(() => expect(title()).toBe('Sem acesso'));
      expect(TestBed.inject(Location).path()).toBe('/painel');
    });

    it.each(['https://example.com', '//example.com'])('never leaves to %s', async (address) => {
      await open(`/entrar?voltar=${encodeURIComponent(address)}`);
      type('userName', 'gestor');
      type('password', 'secret');
      click('Entrar');
      (await expectCall(api, '/api/auth/login')).flush(tokens('1'));
      await showResult();

      await vi.waitFor(() => expect(title()).toBe('Página não encontrada'));
      expect(document.location.host).not.toContain('example');
      expect(loadPage).not.toHaveBeenCalled();
    });

    it('asks for the fields before calling the Api', async () => {
      await open('/entrar');

      type('userName', '  ');
      click('Entrar');
      await showResult();

      expect(root().textContent).toContain('Informe o usuário.');
      expect(root().textContent).toContain('Informe a senha.');
      api.verify();
    });

    it.each([
      [401, { code: 'auth.invalid_credentials' }, 'Usuário ou senha incorretos.'],
      [429, { code: 'auth.too_many_attempts' }, 'Muitas tentativas.'],
      [500, { correlationId: 'abc-1' }, 'informe o código abc-1'],
      [500, null, 'O sistema não está respondendo.'], // the proxy, with the Api down
      [504, '<html>', 'O sistema não está respondendo.'],
      [0, null, 'O sistema não está respondendo.'],
    ])('explains the error %i %j', async (status, body, message) => {
      await open('/entrar');
      type('userName', 'gestor');
      type('password', 'secret');
      click('Entrar');
      const call = await expectCall(api, '/api/auth/login');
      if (status) {
        call.flush(body, { status, statusText: 'No' });
      } else {
        call.error(new ProgressEvent('error'));
      }
      await showResult();

      expect(root().querySelector('[role=alert]')?.textContent).toContain(message);
      expect(saved()).toBeNull();
      expect(root().querySelector<HTMLButtonElement>('[type=submit]')?.disabled).toBe(false);
    });

    it('says why the person is back', async () => {
      await open('/entrar?sessao=encerrada');

      expect(root().querySelector('[role=status]')?.textContent).toContain('sessão terminou');
    });

    it('fills in a test user', async () => {
      await open('/entrar');

      click('operador');
      click('Entrar');

      const call = await expectCall(api, '/api/auth/login');
      expect(call.request.body).toMatchObject({ userName: 'operador' });
      refuse(call, 401);
    });

    it('is not for who already entered', async () => {
      save();
      await open('/entrar');

      expect(url()).toBe('/');
    });
  });

  // The table of docs/produto/visao.md.
  const everyone = ['', 'produtos', 'pedidos'];
  const pages: Record<Role, string[]> = {
    Operator: everyone,
    Buyer: [...everyone, 'sugestoes'],
    Manager: [...everyone, 'sugestoes', 'painel'],
  };
  const titles: Record<string, string> = {
    '': 'Olá, pessoa',
    produtos: 'Produtos e estoque',
    pedidos: 'Pedidos de venda',
    sugestoes: 'Sugestões de compra',
    painel: 'Painel do gestor',
  };

  describe.each(Object.keys(pages) as Role[])('as %s', (role) => {
    beforeEach(() => save('pessoa', role));

    it('shows only the menu of the role', async () => {
      await open('/');

      expect(menu()).toEqual(pages[role]);
    });

    it.each(Object.keys(titles))('opens or refuses /%s', async (path) => {
      await open(`/${path}`);

      expect(title()).toBe(pages[role].includes(path) ? titles[path] : 'Sem acesso');
    });
  });

  it.each(Object.keys(titles))('asks for the login in /%s', async (path) => {
    await open(`/${path}`);

    expect(url()).toMatch(/^\/entrar/);
  });

  it('explains an address that does not exist', async () => {
    save();
    await open('/nada');

    expect(title()).toBe('Página não encontrada');
  });

  it('leaves by the button', async () => {
    save();
    await open('/');

    click('Sair');
    click('Sair');
    (await expectCall(api, '/api/auth/refresh')).flush(tokens('1'));
    (await expectCall(api, '/api/auth/logout')).flush(null);
    await showResult();

    expect(loadPage).toHaveBeenCalledExactlyOnceWith('/entrar');
  });
});
