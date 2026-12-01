import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { toErrorMessage } from '../../core/http/api-error';

/** Reglas compartidas con la API (AuthEndpoints): se validan en ambos lados. */
export const LoginRules = {
  usernameMaxLength: 50,
  usernamePattern: /^[A-Za-z0-9._-]+$/,
  passwordMinLength: 8,
  passwordMaxLength: 128,
} as const;

@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule],
  templateUrl: './login.page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly rules = LoginRules;
  protected readonly submitting = signal(false);
  protected readonly serverError = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    username: ['', [Validators.required, Validators.maxLength(LoginRules.usernameMaxLength), Validators.pattern(LoginRules.usernamePattern)]],
    password: ['', [Validators.required, Validators.minLength(LoginRules.passwordMinLength), Validators.maxLength(LoginRules.passwordMaxLength)]],
  });

  async submit(): Promise<void> {
    this.serverError.set(null);
    if (this.form.invalid) {
      // Muestra los mensajes de todos los campos aunque el usuario no los haya tocado.
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    try {
      await this.auth.login(this.form.getRawValue());
      await this.router.navigate(['/']);
    } catch (error) {
      this.serverError.set(toErrorMessage(error));
      this.form.controls.password.reset();
    } finally {
      this.submitting.set(false);
    }
  }

  /** Un campo muestra errores solo después de que el usuario interactuó con él. */
  protected showErrors(field: 'username' | 'password'): boolean {
    const control = this.form.controls[field];
    return control.invalid && control.touched;
  }
}
