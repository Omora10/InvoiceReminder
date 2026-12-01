import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CurrentUser, LoginRequest } from '../models/api.models';

/**
 * Sesión del usuario. La sesión real vive en una cookie HttpOnly que gestiona el navegador:
 * JavaScript no puede leerla (protege contra robo por XSS). Aquí solo se guarda quién es el usuario.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly user = signal<CurrentUser | null>(null);
  private sessionChecked = false;

  readonly currentUser = this.user.asReadonly();
  readonly isAuthenticated = computed(() => this.user() !== null);

  async login(request: LoginRequest): Promise<void> {
    const user = await firstValueFrom(this.http.post<CurrentUser>('/api/auth/login', request));
    this.user.set(user);
    this.sessionChecked = true;
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>('/api/auth/logout', null));
    } finally {
      this.clearSession();
    }
  }

  /** Consulta una sola vez si la cookie sigue siendo válida (por ejemplo, al recargar la página). */
  async ensureSessionChecked(): Promise<boolean> {
    if (!this.sessionChecked) {
      try {
        this.user.set(await firstValueFrom(this.http.get<CurrentUser>('/api/auth/me')));
      } catch {
        this.user.set(null);
      }
      this.sessionChecked = true;
    }
    return this.isAuthenticated();
  }

  /** La sesión expiró o se cerró: el siguiente acceso protegido vuelve al login. */
  clearSession(): void {
    this.user.set(null);
    this.sessionChecked = true;
  }
}
