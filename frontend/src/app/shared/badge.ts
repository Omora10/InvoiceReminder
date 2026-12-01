import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ReminderOutcome } from '../core/models/api.models';
import { Label, outcomeLabel, statusLabel } from './labels';

/** Etiqueta de color para el estado de una factura. */
@Component({
  selector: 'app-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge badge--{{ label().tone }}" [title]="status()">{{ label().text }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  protected readonly label = computed<Label>(() => statusLabel(this.status()));
}

/** Etiqueta de color para el resultado de procesar una factura. */
@Component({
  selector: 'app-outcome-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge badge--{{ label().tone }}">{{ label().text }}</span>`,
})
export class OutcomeBadge {
  readonly outcome = input.required<ReminderOutcome>();
  protected readonly label = computed<Label>(() => outcomeLabel(this.outcome()));
}
