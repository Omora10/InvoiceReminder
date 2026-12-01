import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';

/** Endpoints donde un 401 es una respuesta esperada y no significa "sesión expirada". */
const AUTH_ENDPOINTS = ['/api/auth/login', '/api/auth/me'];

/**
 * Si la API responde 401 en cualquier otra petición, la cookie expiró: se limpia la sesión
 * y se vuelve al login. Así ningún componente tiene que repetir esta lógica.
 */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !AUTH_ENDPOINTS.includes(request.url)) {
        auth.clearSession();
        void router.navigate(['/login']);
      }
      return throwError(() => error);
    }),
  );
};
