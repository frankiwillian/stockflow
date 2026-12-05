import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { App } from './app';
import { SLEEPS, SLOW_AFTER_MS, WakeUp, wakeUpInterceptor } from './wake-up';

function setUp(sleeps: boolean) {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors([wakeUpInterceptor])),
      provideHttpClientTesting(),
      { provide: SLEEPS, useValue: sleeps },
    ],
  });
  return {
    http: TestBed.inject(HttpClient),
    api: TestBed.inject(HttpTestingController),
    wakeUp: TestBed.inject(WakeUp),
  };
}

describe('WakeUp', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('says the demonstration is waking up while a call of the Api is slow', () => {
    const { http, api, wakeUp } = setUp(true);
    void firstValueFrom(http.get('/api/products'));

    vi.advanceTimersByTime(SLOW_AFTER_MS - 1);
    expect(wakeUp.isWaking()).toBe(false);
    vi.advanceTimersByTime(1);
    expect(wakeUp.isWaking()).toBe(true);

    api.expectOne('/api/products').flush([]);
    expect(wakeUp.isWaking()).toBe(false);
  });

  it('stops saying it when the slow call fails', () => {
    const { http, api, wakeUp } = setUp(true);
    void firstValueFrom(http.get('/api/products')).catch(() => undefined);
    vi.advanceTimersByTime(SLOW_AFTER_MS);

    api.expectOne('/api/products').flush(null, { status: 504, statusText: 'Timeout' });

    expect(wakeUp.isWaking()).toBe(false);
  });

  it('says nothing about a quick call', () => {
    const { http, api, wakeUp } = setUp(true);
    void firstValueFrom(http.get('/api/products'));

    api.expectOne('/api/products').flush([]);
    vi.advanceTimersByTime(SLOW_AFTER_MS);

    expect(wakeUp.isWaking()).toBe(false);
  });

  it('says nothing where the Api never sleeps', () => {
    const { http, wakeUp } = setUp(false);
    void firstValueFrom(http.get('/api/products'));

    vi.advanceTimersByTime(SLOW_AFTER_MS);

    expect(wakeUp.isWaking()).toBe(false);
  });

  it('shows the notice on any screen', () => {
    const { http } = setUp(true);
    const app = TestBed.createComponent(App);
    void firstValueFrom(http.get('/api/products'));

    vi.advanceTimersByTime(SLOW_AFTER_MS);
    app.detectChanges();

    const status = (app.nativeElement as HTMLElement).querySelector('[role="status"]');
    expect(status?.textContent).toContain('A demonstração estava dormindo');
  });
});
