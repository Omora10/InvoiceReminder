import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('guarda el usuario al iniciar sesión', async () => {
    const login = service.login({ username: 'admin', password: 'una-clave-larga' });
    const request = http.expectOne('/api/auth/login');
    expect(request.request.method).toBe('POST');
    request.flush({ username: 'admin' });
    await login;

    expect(service.isAuthenticated()).toBe(true);
    expect(service.currentUser()?.username).toBe('admin');
  });

  it('consulta la sesión una sola vez y trata un 401 como "sin sesión"', async () => {
    const first = service.ensureSessionChecked();
    http.expectOne('/api/auth/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(await first).toBe(false);

    expect(await service.ensureSessionChecked()).toBe(false);
    http.expectNone('/api/auth/me');
  });

  it('limpia la sesión al cerrar sesión', async () => {
    const login = service.login({ username: 'admin', password: 'una-clave-larga' });
    http.expectOne('/api/auth/login').flush({ username: 'admin' });
    await login;

    const logout = service.logout();
    http.expectOne('/api/auth/logout').flush(null, { status: 204, statusText: 'No Content' });
    await logout;

    expect(service.isAuthenticated()).toBe(false);
  });
});
