import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { testApp } from '../testing/app';
import { expectCall, refuse, save, saved, tokens } from '../testing/auth';
import { Role } from './auth/session-store';

describe('App', () => {
  const app = testApp();
  const { open, url, root, title, type, click, loadPage, show: showResult } = app;
  const menu = () =>
    [...root().querySelectorAll('mat-nav-list a')].map((a) => a.getAttribute('href')?.slice(1));

  describe('login', () => {
    it('opens the page that the person wanted', async () => {
      await open('/produtos');
      expect(url()).toBe('/entrar?voltar=%2Fprodutos');

      type('userName', 'gestor');
      type('password', 'secret');
      click('Entrar');
      const call = await expectCall(app.api(), '/api/auth/login');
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
      (await expectCall(app.api(), '/api/auth/login')).flush(tokens('1', 'operador', 'Operator'));
      await showResult();

      await vi.waitFor(() => expect(title()).toBe('Sem acesso'));
      expect(TestBed.inject(Location).path()).toBe('/painel');
    });

    it.each(['https://example.com', '//example.com'])('never leaves to %s', async (address) => {
      await open(`/entrar?voltar=${encodeURIComponent(address)}`);
      type('userName', 'gestor');
      type('password', 'secret');
      click('Entrar');
      (await expectCall(app.api(), '/api/auth/login')).flush(tokens('1'));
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
      app.api().verify();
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
      const call = await expectCall(app.api(), '/api/auth/login');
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

      const call = await expectCall(app.api(), '/api/auth/login');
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
  const all = ['', 'produtos', 'reposicao', 'pedidos', 'sugestoes', 'painel'];
  const pages: Record<Role, string[]> = {
    Operator: ['', 'produtos', 'pedidos'],
    Buyer: all.filter((path) => path !== 'painel'),
    Manager: all,
  };
  const titles: Record<string, string> = {
    '': 'Olá, pessoa',
    produtos: 'Produtos e estoque',
    reposicao: 'Reposição',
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
    (await expectCall(app.api(), '/api/auth/refresh')).flush(tokens('1'));
    (await expectCall(app.api(), '/api/auth/logout')).flush(null);
    await showResult();

    expect(loadPage).toHaveBeenCalledExactlyOnceWith('/entrar');
  });
});
