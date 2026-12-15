import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core'
import { ReactiveFormsModule } from '@angular/forms'
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco'
import { FormlyModule } from '@ngx-formly/core'
import { AdminRolesService, PermissionGroup, RoleResponse, RoleWriteRequest } from 'app/api'
import { UserService } from 'app/core/user/user.service'
import { BaseFormComponent } from 'app/shared/abstracts'
import { FormActionButtonsComponent } from 'app/shared/components/form-action-buttons/form-action-buttons.component'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
import { ButtonModule } from 'primeng/button'
import { Observable, tap } from 'rxjs'
import { PermissionPickerComponent } from './permission-picker.component'

@Component({
  selector: 'app-role-form',
  imports: [
    ReactiveFormsModule,
    FormlyModule,
    ButtonModule,
    TranslocoPipe,
    FormActionButtonsComponent,
    PermissionPickerComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './role-form.component.html',
})
export class RoleFormComponent extends BaseFormComponent<RoleResponse> {
  private readonly roles = inject(AdminRolesService)
  private readonly users = inject(UserService)
  private readonly transloco = inject(TranslocoService)
  private readonly feedback = inject(AdminFeedbackService)

  protected readonly canWrite = this.users.hasPermission('role.write')
  protected readonly catalog = signal<PermissionGroup[]>([])

  override ngOnInit(): void {
    super.ngOnInit()
    this.roles.listPermissionCatalog().subscribe({
      next: (groups) => this.catalog.set(groups),
      error: (error: unknown) => this.feedback.httpError(error),
    })
  }

  protected initFormFields(): void {
    this.fields = [
      {
        key: 'name',
        type: 'input',
        props: {
          label: 'admin.system.roles.fields.name',
          required: true,
          maxLength: 100,
          disabled: !this.canWrite,
          translate: true,
        },
      },
    ]
  }

  protected onPermissionsChange(permissions: string[]): void {
    this.model.permissions = permissions
    this.cdr.markForCheck()
  }

  protected getById(id: string, isArchiveView: boolean): Observable<RoleResponse> {
    return isArchiveView ? this.roles.getArchivedRole(id) : this.roles.getRole(id)
  }

  protected create(data: Partial<RoleResponse>): Observable<RoleResponse> {
    const body: RoleWriteRequest = { name: data.name!, permissions: data.permissions ?? [] }
    return this.roles.createRole(body).pipe(this.notify('admin.common.saved'))
  }

  protected update(id: string, data: Partial<RoleResponse>): Observable<RoleResponse> {
    const body: RoleWriteRequest = { name: data.name!, permissions: data.permissions ?? [] }
    return this.roles.updateRole(id, body).pipe(this.notify('admin.common.saved'))
  }

  protected delete(id: string): Observable<RoleResponse> {
    return this.roles.deleteRole(id).pipe(this.notify('admin.common.deleted'))
  }

  protected mapToModel(data: RoleResponse): Partial<RoleResponse> {
    return { name: data.name, permissions: data.permissions ?? [] }
  }

  protected getDeleteTitle(): string {
    return this.transloco.translate('admin.system.roles.deleteTitle')
  }

  protected getDeleteMessage(): string {
    return this.transloco.translate('admin.system.roles.deleteMessage', { name: this.model.name })
  }

  private notify(successKey: string) {
    return tap<RoleResponse>({
      next: () => this.feedback.success(successKey),
      error: (error: unknown) => this.feedback.httpError(error),
    })
  }
}
