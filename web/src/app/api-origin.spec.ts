import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { expectCall, jwt, sharedLock, tokenOf, tokens } from '../testing/auth';
import { API_ORIGIN, apiOriginInterceptor } from './api-origin';
import { LOAD_PAGE, SESSION_LOCK } from './auth/browser';
import { Session } from './auth/session';
import { sessionInterceptor } from './auth/session-interceptor';

function setUp(origin: string) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(withInterceptors([sessionInterceptor, apiOriginInterceptor])),
      provideHttpClientTesting(),
      { provide: API_ORIGIN, useValue: origin },
      { provide: SESSION_LOCK, useValue: sharedLock() },
      { provide: LOAD_PAGE, useValue: vi.fn() },
    ],
  });
  return { http: TestBed.inject(HttpClient), api: TestBed.inject(HttpTestingController) };
}

describe('API_ORIGIN', () => {
  beforeEach(() => localStorage.clear());

  it('sends the calls of the Api to its domain, with the token', async () => {
    const { http, api } = setUp('https://api.example');
    const login = TestBed.inject(Session).login('gestor', 'x');
    (await expectCall(api, 'https://api.example/api/auth/login')).flush(tokens('1'));
    await login;

    void firstValueFrom(http.get('/api/products'));

    expect(tokenOf(await expectCall(api, 'https://api.example/api/products'))).toBe(
      `Bearer ${jwt('1')}`,
    );
  });

  it('leaves the files of the panel where they are', async () => {
    const { http, api } = setUp('https://api.example');

    void firstValueFrom(http.get('/icons.svg', { responseType: 'text' }));

    await expectCall(api, '/icons.svg');
  });

  it('keeps the same domain when there is none', async () => {
    const { api } = setUp('');

    void TestBed.inject(Session)
      .login('gestor', 'x')
      .catch(() => undefined);

    await expectCall(api, '/api/auth/login');
  });
});
