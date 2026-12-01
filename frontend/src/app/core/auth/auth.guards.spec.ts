import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthService } from './auth.service';
import { authGuard, guestGuard } from './auth.guards';

@Component({ template: 'dashboard' })
class FakeDashboard {}

@Component({ template: 'login' })
class FakeLogin {}

/**
 * Los guards se prueban navegando con el router real: así se detecta un inject() usado fuera
 * del contexto de inyección (error NG0203), que una llamada directa a la función no revela.
 */
describe('guards de autenticación', () => {
  let loggedIn: boolean;

  beforeEach(() => {
    loggedIn = false;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'login', component: FakeLogin, canActivate: [guestGuard] },
          { path: '', component: FakeDashboard, canActivate: [authGuard] },
        ]),
        // Respuesta asíncrona, como la de la API real.
        { provide: AuthService, useValue: { ensureSessionChecked: () => Promise.resolve(loggedIn) } },
      ],
    });
  });

  it('sin sesión, el dashboard redirige al login', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/');

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toContain('login');
  });

  it('con sesión, el dashboard se muestra', async () => {
    loggedIn = true;
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(harness.routeNativeElement?.textContent).toContain('dashboard');
  });

  it('con sesión, el login redirige al dashboard', async () => {
    loggedIn = true;
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/login');

    expect(TestBed.inject(Router).url).toBe('/');
  });
});
