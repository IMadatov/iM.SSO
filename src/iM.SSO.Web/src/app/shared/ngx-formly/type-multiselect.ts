import { AsyncPipe } from '@angular/common'
import { Component, ChangeDetectionStrategy, Type } from '@angular/core'
import { ReactiveFormsModule } from '@angular/forms'
import { FieldType, FieldTypeConfig, FormlyFieldConfig, FormlyModule } from '@ngx-formly/core'
import { FormlyFieldSelectProps, FormlySelectModule } from '@ngx-formly/core/select'
import { FormlyFieldProps } from '@ngx-formly/primeng/form-field'
import { OverlayOptions } from 'primeng/api'
import { MultiSelectModule } from 'primeng/multiselect'

interface SelectProps extends FormlyFieldProps, FormlyFieldSelectProps {
  filter?: boolean
  filterBy?: string
  showClear?: boolean
  /** PrimeNG panel max height. Default shrinks to options instead of a tall empty panel. */
  scrollHeight?: string
  showToggleAll?: boolean
}

export interface FormlySelectFieldConfig extends FormlyFieldConfig<SelectProps> {
  type: 'multiselect' | Type<TypeMultiSelect>
}

/** Keep the panel above DynamicDialog (modal z-index starts at 1100). */
const MULTISELECT_OVERLAY: OverlayOptions = { baseZIndex: 1200 }

@Component({
  // eslint-disable-next-line @angular-eslint/component-selector
  selector: 'type-multiselect',
  standalone: true,
  imports: [ReactiveFormsModule, MultiSelectModule, FormlyModule, FormlySelectModule, AsyncPipe],
  template: `
    <p-multiselect
      [placeholder]="props.placeholder"
      [options]="(props.options | formlySelectOptions: field | async) || []"
      [formControl]="formControl"
      [formlyAttributes]="field"
      [showClear]="props.showClear ?? !props.required"
      appendTo="body"
      [filter]="props.filter ?? false"
      [filterBy]="props.filterBy ?? 'label'"
      [optionLabel]="'label'"
      [optionValue]="'value'"
      [showToggleAll]="props.showToggleAll ?? false"
      [scrollHeight]="props.scrollHeight ?? 'auto'"
      [overlayOptions]="overlayOptions"
      (onChange)="props.change && props.change(field, $event)"
      [maxSelectedLabels]="3"
      fluid
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TypeMultiSelect extends FieldType<FieldTypeConfig<SelectProps>> {
  protected readonly overlayOptions = MULTISELECT_OVERLAY
}
