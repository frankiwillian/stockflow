import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentInjector, createEnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  expectCall,
  jwt,
  refuse,
  save,
  saved,
  settle,
  sharedLock,
  tokenOf,
  tokens,
} from '../../testing/auth';
import { LOAD_PAGE, Lock, SESSION_LOCK } from './browser';
import { Session } from './session';
import { sessionInterceptor } from './session-interceptor';
import { SESSION_KEY } from './session-store';

const REFRESH = '/api/auth/refresh';
const LOGOUT = '/api/auth/logout';

interface Tab {
  session: Session;
  http: HttpClient;
  api: HttpTestingController;
  loadPage: ReturnType<typeof vi.fn>;
}

/** Each call is another tab: its own memory, and the same localStorage. */
function openTab(lock: Lock = sharedLock()): Tab {
  const loadPage = vi.fn();
  const tab = createEnvironmentInjector(
    [
      Session,
      provideHttpClient(withInterceptors([sessionInterceptor])),
      provideHttpClientTesting(),
      { provide: SESSION_LOCK, useValue: lock },
      { provide: LOAD_PAGE, useValue: loadPage },
    ],
    TestBed.inject(EnvironmentInjector),
  );
  return {
    session: tab.get(Session),
    http: tab.get(HttpClient),
    api: tab.get(HttpTestingController),
    loadPage,
  };
}

describe('Session', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  afterEach(() => vi.useRealTimers());

  async function signIn(tab: Tab, id = '1'): Promise<void> {
    const login = tab.session.login('gestor', 'secret');
    (await expectCall(tab.api, '/api/auth/login')).flush(tokens(id));
    await login;
  }

  it('keeps only the refresh token in the browser', async () => {
    const tab = openTab();

    await signIn(tab);

    expect(tab.session.user()).toEqual({ userName: 'gestor', role: 'Manager' });
    expect(saved()).toEqual({ refreshToken: 'refresh-1', userName: 'gestor', role: 'Manager' });
    expect(JSON.stringify(localStorage)).not.toContain(jwt('1'));
  });

  it('sends the token to the Api and to nobody else', async () => {
    const tab = openTab();
    await signIn(tab);

    tab.http.get('/api/products').subscribe();
    tab.http.get('https://example.com/api/products').subscribe();

    expect(tokenOf(await expectCall(tab.api, '/api/products'))).toBe(`Bearer ${jwt('1')}`);
    expect(tokenOf(await expectCall(tab.api, 'https://example.com/api/products'))).toBeNull();
  });

  it('continues the session after a reload', async () => {
    save();
    const tab = openTab();
    expect(tab.session.user()?.userName).toBe('gestor');

    tab.http.get('/api/products').subscribe();
    const refresh = await expectCall(tab.api, REFRESH);
    expect(refresh.request.body).toEqual({ refreshToken: 'refresh-0' });
    refresh.flush(tokens('1'));

    expect(tokenOf(await expectCall(tab.api, '/api/products'))).toBe(`Bearer ${jwt('1')}`);
    expect(saved()?.refreshToken).toBe('refresh-1');
  });

  it('ignores something unreadable in the browser', () => {
    localStorage.setItem(SESSION_KEY, '{oops');

    expect(openTab().session.user()).toBeNull();
  });

  it('renews the token a little before its end, and not earlier', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    const tab = openTab();
    await signIn(tab);

    vi.setSystemTime(Date.now() + 14 * 60_000);
    expect(await tab.session.accessToken()).toBe(jwt('1'));

    vi.setSystemTime(Date.now() + 45_000);
    const next = tab.session.accessToken();
    (await expectCall(tab.api, REFRESH)).flush(tokens('2'));
    expect(await next).toBe(jwt('2'));
  });

  it('renews once for calls at the same time', async () => {
    save();
    const tab = openTab();

    tab.http.get('/api/products').subscribe();
    tab.http.get('/api/replenishment').subscribe();
    (await expectCall(tab.api, REFRESH)).flush(tokens('1'));

    expect(tokenOf(await expectCall(tab.api, '/api/products'))).toBe(`Bearer ${jwt('1')}`);
    expect(tokenOf(await expectCall(tab.api, '/api/replenishment'))).toBe(`Bearer ${jwt('1')}`);
    tab.api.verify();
  });

  it('never trades the same refresh token in two tabs', async () => {
    save();
    const lock = sharedLock();
    const first = openTab(lock);
    const second = openTab(lock);

    const tokensOfTabs = [first.session.accessToken(), second.session.accessToken()];
    const refresh = await expectCall(first.api, REFRESH);
    second.api.expectNone(REFRESH);
    refresh.flush(tokens('1'));

    const other = await expectCall(second.api, REFRESH);
    expect(other.request.body).toEqual({ refreshToken: 'refresh-1' });
    other.flush(tokens('2'));
    expect(await Promise.all(tokensOfTabs)).toEqual([jwt('1'), jwt('2')]);
  });

  it('goes to the login when the Api refuses the refresh token', async () => {
    save();
    const tab = openTab();

    const call = firstValueFrom(tab.http.get('/api/products'));
    refuse(await expectCall(tab.api, REFRESH), 401, 'auth.invalid_refresh_token');

    await expect(call).rejects.toMatchObject({ status: 401 });
    expect(saved()).toBeNull();
    expect(tab.loadPage).toHaveBeenCalledExactlyOnceWith('/entrar?sessao=encerrada&voltar=%2F');
    tab.api.verify();
  });

  it('keeps the session when the Api is out of reach', async () => {
    save();
    const tab = openTab();

    const call = firstValueFrom(tab.http.get('/api/products'));
    (await expectCall(tab.api, REFRESH)).error(new ProgressEvent('error'));

    await expect(call).rejects.toMatchObject({ status: 0 });
    expect(saved()?.refreshToken).toBe('refresh-0');
    expect(tab.loadPage).not.toHaveBeenCalled();

    const again = tab.session.accessToken();
    (await expectCall(tab.api, REFRESH)).flush(tokens('1'));
    expect(await again).toBe(jwt('1'));
  });

  it('tries again when another tab without the lock is trading the token', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout'] });
    save();
    const tab = openTab();

    const token = tab.session.accessToken();
    refuse(await expectCall(tab.api, REFRESH), 409);
    await settle();
    save('gestor', 'Manager', 'refresh-of-the-other');
    await vi.advanceTimersByTimeAsync(300);

    const refresh = await expectCall(tab.api, REFRESH);
    expect(refresh.request.body).toEqual({ refreshToken: 'refresh-of-the-other' });
    refresh.flush(tokens('2'));
    expect(await token).toBe(jwt('2'));
  });

  it('repeats a call once with another token when the Api refuses this one', async () => {
    const tab = openTab();
    await signIn(tab);

    const call = firstValueFrom(tab.http.get('/api/products'));
    refuse(await expectCall(tab.api, '/api/products'), 401, 'auth.unauthenticated');
    (await expectCall(tab.api, REFRESH)).flush(tokens('2'));
    const repeated = await expectCall(tab.api, '/api/products');
    expect(tokenOf(repeated)).toBe(`Bearer ${jwt('2')}`);
    refuse(repeated, 401, 'auth.unauthenticated');

    await expect(call).rejects.toMatchObject({ status: 401 });
    tab.api.verify();
  });

  it('passes the other errors on', async () => {
    const tab = openTab();
    await signIn(tab);

    const call = firstValueFrom(tab.http.get('/api/reports/abc'));
    refuse(await expectCall(tab.api, '/api/reports/abc'), 403, 'auth.forbidden');

    await expect(call).rejects.toMatchObject({ status: 403 });
    tab.api.verify();
  });

  it('ends the session in the Api and in the browser', async () => {
    const tab = openTab();
    await signIn(tab);

    const logout = tab.session.logout();
    const call = await expectCall(tab.api, LOGOUT);
    expect(tokenOf(call)).toBe(`Bearer ${jwt('1')}`);
    call.flush(null);
    await logout;

    expect(saved()).toBeNull();
    expect(tab.loadPage).toHaveBeenCalledWith('/entrar');
  });

  it('renews an old token to be able to leave', async () => {
    save();
    const tab = openTab();

    const logout = tab.session.logout();
    (await expectCall(tab.api, REFRESH)).flush(tokens('1'));
    const call = await expectCall(tab.api, LOGOUT);
    expect(tokenOf(call)).toBe(`Bearer ${jwt('1')}`);
    call.flush(null);
    await logout;

    expect(saved()).toBeNull();
  });

  it('does not end the session of another person that entered meanwhile', async () => {
    const tab = openTab();
    await signIn(tab);

    const logout = tab.session.logout();
    const call = await expectCall(tab.api, LOGOUT);
    save('gestor2');
    call.flush(null);
    await logout;

    expect(saved()?.userName).toBe('gestor2');
  });

  it('leaves even without the Api', async () => {
    save();
    const tab = openTab();

    const logout = tab.session.logout();
    (await expectCall(tab.api, REFRESH)).error(new ProgressEvent('error'));
    await logout;

    expect(saved()).toBeNull();
    expect(tab.loadPage).toHaveBeenCalledWith('/entrar');
  });

  it('does not bring the session back when another tab renews during the logout', async () => {
    save();
    const lock = sharedLock();
    const leaving = openTab(lock);
    const other = openTab(lock);

    const logout = leaving.session.logout();
    (await expectCall(leaving.api, REFRESH)).flush(tokens('1'));
    const call = await expectCall(leaving.api, LOGOUT);
    const token = other.session.accessToken();
    call.flush(null);
    await logout;

    expect(await token).toBeNull();
    expect(saved()).toBeNull();
    other.api.verify();
  });

  describe('when another tab changes the session', () => {
    const change = (key: string | null = SESSION_KEY) =>
      window.dispatchEvent(new StorageEvent('storage', { key }));

    it('leaves with it', () => {
      save();
      const tab = openTab();

      localStorage.clear();
      change(null);

      expect(tab.loadPage).toHaveBeenCalledWith('/entrar');
    });

    it('starts over with another person', () => {
      save('gestor');
      const tab = openTab();

      save('gestor2');
      change();

      expect(tab.loadPage).toHaveBeenCalledWith('/');
    });

    it('never uses the tokens of another person, even before the notice', async () => {
      save('gestor');
      const tab = openTab();

      save('gestor2');

      expect(await tab.session.accessToken()).toBeNull();
      expect(tab.loadPage).toHaveBeenCalledWith('/');
      tab.api.verify();
    });

    it('follows a new role and stays where it is', () => {
      save('gestor', 'Manager');
      const tab = openTab();

      save('gestor', 'Operator', 'refresh-1');
      change();

      expect(tab.session.user()?.role).toBe('Operator');
      expect(tab.loadPage).not.toHaveBeenCalled();
    });

    it('loads again a frozen page that had left, even with the same person', async () => {
      save();
      const tab = openTab();
      const logout = tab.session.logout();
      (await expectCall(tab.api, REFRESH)).error(new ProgressEvent('error'));
      await logout;

      save();
      window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));

      expect(tab.loadPage).toHaveBeenLastCalledWith('/');
    });

    it('checks again when the back button brings a frozen page', () => {
      save();
      const tab = openTab();

      localStorage.clear();
      window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));

      expect(tab.loadPage).toHaveBeenCalledWith('/entrar');
    });
  });
});
