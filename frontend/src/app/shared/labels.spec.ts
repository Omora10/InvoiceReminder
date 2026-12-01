import { HttpErrorResponse } from '@angular/common/http';
import { toErrorMessage } from '../core/http/api-error';
import { outcomeLabel, ReminderTypePipe, statusLabel } from './labels';

describe('etiquetas', () => {
  it('traduce los estados conocidos', () => {
    expect(statusLabel('primerrecordatorio')).toEqual({ text: 'Primer recordatorio', tone: 'info' });
    expect(statusLabel('desactivado').tone).toBe('danger');
  });

  it('muestra los estados desconocidos tal cual para no ocultar datos', () => {
    expect(statusLabel('pagada')).toEqual({ text: 'pagada', tone: 'neutral' });
  });

  it('traduce resultados y tipos de recordatorio', () => {
    expect(outcomeLabel('EmailFailed').text).toBe('Correo fallido');
    expect(new ReminderTypePipe().transform('DeactivationNotice')).toBe('Aviso de desactivación');
  });
});

describe('toErrorMessage', () => {
  it('usa el detalle de ProblemDetails', () => {
    const error = new HttpErrorResponse({ status: 409, error: { detail: 'Ya hay una ejecución en curso.' } });
    expect(toErrorMessage(error)).toBe('Ya hay una ejecución en curso.');
  });

  it('usa el primer error de validación', () => {
    const error = new HttpErrorResponse({ status: 400, error: { title: 'Validación', errors: { password: ['Muy corta.'] } } });
    expect(toErrorMessage(error)).toBe('Muy corta.');
  });

  it('explica cuando el servidor no responde', () => {
    expect(toErrorMessage(new HttpErrorResponse({ status: 0 }))).toContain('No se pudo conectar');
  });
});
