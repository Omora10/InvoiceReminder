import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

// inject() solo funciona en el contexto de inyección, es decir, ANTES del primer await.
// Por eso los servicios se obtienen al principio y después se espera la respuesta de la API.

/** Solo deja entrar con sesión iniciada; si no, redirige al login. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return (await auth.ensureSessionChecked()) || router.createUrlTree(['/login']);
};

/** Evita mostrar el login a quien ya tiene sesión. */
export const guestGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return !(await auth.ensureSessionChecked()) || router.createUrlTree(['/']);
};
