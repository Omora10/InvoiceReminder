import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from '../models/api.models';

/** Convierte cualquier error HTTP en un mensaje legible para el usuario. */
export function toErrorMessage(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Ocurrió un error inesperado.';
  }

  if (error.status === 0) {
    return 'No se pudo conectar con el servidor. ¿Está corriendo la API?';
  }
  if (error.status === 429) {
    return 'Demasiados intentos. Espera un minuto e inténtalo de nuevo.';
  }

  const problem = error.error as ProblemDetails | null;
  const firstValidationError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
  return problem?.detail ?? firstValidationError ?? problem?.title ?? `Error ${error.status}.`;
}
