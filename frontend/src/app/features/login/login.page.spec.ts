import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { LoginPage } from './login.page';

/** Las pruebas usan el formulario como lo haría una persona: escriben en los campos y lo envían. */
describe('LoginPage', () => {
  let fixture: ComponentFixture<LoginPage>;
  let auth: { login: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    auth = { login: vi.fn().mockResolvedValue(undefined) };
    TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
    fixture = TestBed.createComponent(LoginPage);
    fixture.detectChanges();
  });

  const element = () => fixture.nativeElement as HTMLElement;

  function type(name: 'username' | 'password', value: string): void {
    const input = element().querySelector<HTMLInputElement>(`input[formControlName="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(): Promise<void> {
    element().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('no llama a la API si el formulario está vacío y muestra los errores', async () => {
    await submit();

    expect(auth.login).not.toHaveBeenCalled();
    expect(element().textContent).toContain('El usuario es obligatorio.');
    expect(element().textContent).toContain('La contraseña es obligatoria.');
  });

  it('rechaza usuarios con caracteres no permitidos y contraseñas cortas', async () => {
    type('username', 'admin con espacios');
    type('password', 'corta');

    await submit();

    expect(auth.login).not.toHaveBeenCalled();
    expect(element().textContent).toContain('Solo letras, números, punto, guion y guion bajo.');
    expect(element().textContent).toContain('Mínimo 8 caracteres.');
  });

  it('inicia sesión y navega al dashboard con datos válidos', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    type('username', 'admin');
    type('password', 'una-clave-larga');

    await submit();

    expect(auth.login).toHaveBeenCalledWith({ username: 'admin', password: 'una-clave-larga' });
    expect(navigate).toHaveBeenCalledWith(['/']);
  });

  it('muestra el mensaje de la API cuando las credenciales son incorrectas', async () => {
    auth.login.mockRejectedValue(
      new HttpErrorResponse({ status: 401, error: { detail: 'Usuario o contraseña incorrectos.' } }),
    );
    type('username', 'admin');
    type('password', 'clave-incorrecta');

    await submit();

    expect(element().querySelector('[role="alert"]')?.textContent).toContain('Usuario o contraseña incorrectos.');
  });
});
