import { Component, ChangeDetectionStrategy, Type } from '@angular/core'
import { ReactiveFormsModule } from '@angular/forms'
import { FieldType, FieldTypeConfig, FormlyFieldConfig, FormlyModule } from '@ngx-formly/core'
import { FormlyFieldProps } from '@ngx-formly/primeng/form-field'
import { InputTextModule } from 'primeng/inputtext'

type InputProps = FormlyFieldProps

export interface FormlyInputFieldConfig extends FormlyFieldConfig<InputProps> {
  type: 'input' | Type<TypeInput>
}

/**
 * Full-width Formly input. Stock `@ngx-formly/primeng` input omits PrimeNG `fluid`,
 * so email/name fields stay content-sized while selects stretch.
 */
@Component({
  // eslint-disable-next-line @angular-eslint/component-selector
  selector: 'type-input',
  standalone: true,
  imports: [ReactiveFormsModule, InputTextModule, FormlyModule],
  template: `
    @if (props.type !== 'number') {
      <input
        pInputText
        fluid
        [type]="props.type || 'text'"
        [formControl]="formControl"
        [formlyAttributes]="field"
      />
    } @else {
      <input type="number" pInputText fluid [formControl]="formControl" [formlyAttributes]="field" />
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TypeInput extends FieldType<FieldTypeConfig<InputProps>> {}
