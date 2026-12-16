import { HttpErrorResponse } from '@angular/common/http'
import { ChangeDetectionStrategy, Component, inject } from '@angular/core'
import { AbstractControl, ReactiveFormsModule } from '@angular/forms'
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco'
import { FormlyModule } from '@ngx-formly/core'
import {
  AdminClientsService,
  ClientCreateRequest,
  ClientResponse,
  ClientSecretResponse,
  ClientUpdateRequest,
} from 'app/api'
import { UserService } from 'app/core/user/user.service'
import { BaseFormComponent } from 'app/shared/abstracts'
import { FormActionButtonsComponent } from 'app/shared/components/form-action-buttons/form-action-buttons.component'
import { AdminFeedbackService } from 'app/shared/services/admin-feedback.service'
import { MessageService } from 'primeng/api'
import { ButtonModule } from 'primeng/button'
import { DialogService } from 'primeng/dynamicdialog'
import { map, Observable, tap } from 'rxjs'
import { slugClientId } from '../common/client-id-slug'
import {
  ClientSecretDialogComponent,
  ClientSecretDialogData,
} from './client-secret-dialog.component'

type ClientFormModel = {
  id?: string
  clientId?: string
  name?: string
  redirectUrisText?: string
  requestsPerSecond?: number
  isEnabled?: boolean
}

function splitRedirectUris(text: string | undefined): string[] {
  if (!text?.trim()) return []
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

function joinRedirectUris(uris: string[] | undefined): string {
  return (uris ?? []).join('\n')
}

@Component({
  selector: 'app-client-form',
  imports: [ReactiveFormsModule, FormlyModule, ButtonModule, TranslocoPipe, FormActionButtonsComponent],
  providers: [DialogService],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './client-form.component.html',
})
export class ClientFormComponent extends BaseFormComponent<ClientFormModel> {
  private readonly clients = inject(AdminClientsService)
  private readonly users = inject(UserService)
  private readonly transloco = inject(TranslocoService)
  private readonly feedback = inject(AdminFeedbackService)
  private readonly messages = inject(MessageService)
  private readonly dialogService = inject(DialogService)

  protected readonly canWrite = this.users.hasPermission('clients.manage')
  protected createInFlight = false
  private clientIdManuallyEdited = false
  private applyingClientIdSlug = false

  protected initFormFields(): void {
    const readOnly = !this.canWrite || this.isArchiveView
    const autoSlugClientId = !this.isEditMode && !readOnly

    this.fields = [
      {
        key: 'name',
        type: 'input',
        props: {
          label: 'admin.system.clients.fields.name',
          required: true,
          maxLength: 200,
          disabled: readOnly,
          translate: true,
        },
        hooks: autoSlugClientId
          ? {
              onInit: (field) => {
                field.formControl?.valueChanges.subscribe((value: string) => this.syncClientIdFromName(value))
              },
            }
          : undefined,
      },
      {
        key: 'clientId',
        type: 'input',
        props: {
          label: 'admin.system.clients.fields.clientId',
          required: true,
          maxLength: 128,
          disabled: readOnly || this.isEditMode,
          translate: true,
        },
        hooks: autoSlugClientId
          ? {
              onInit: (field) => {
                field.formControl?.valueChanges.subscribe(() => {
                  if (!this.applyingClientIdSlug && field.formControl?.dirty) {
                    this.clientIdManuallyEdited = true
                  }
                })
              },
            }
          : undefined,
      },
      {
        key: 'redirectUrisText',
        type: 'textarea',
        props: {
          label: 'admin.system.clients.fields.redirectUris',
          rows: 4,
          required: !this.isEditMode && !readOnly,
          disabled: readOnly,
          translate: true,
        },
      },
      {
        key: 'requestsPerSecond',
        type: 'input-number',
        props: {
          label: 'admin.system.clients.fields.requestsPerSecond',
          required: true,
          min: 1,
          disabled: readOnly,
          translate: true,
        },
      },
      {
        key: 'isEnabled',
        type: 'checkbox',
        defaultValue: true,
        props: {
          label: 'admin.system.clients.fields.isEnabled',
          disabled: readOnly,
          translate: true,
        },
      },
    ]
  }

  override onSubmit(): void {
    if (!this.isEditMode && !splitRedirectUris(this.model.redirectUrisText).length) {
      const control = this.form.get('redirectUrisText')
      control?.setErrors({ required: true })
      control?.markAsTouched()
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched()
      return
    }

    setTimeout(() => this.loadingService.show())

    if (this.isEditMode) {
      this.update(this.id!, this.model).subscribe({
        next: () => {
          setTimeout(() => this.loadingService.hide())
          this.dialogRef?.close(true)
        },
        error: (error: unknown) => {
          setTimeout(() => this.loadingService.hide())
          this.showClientHttpError(error)
        },
      })
      return
    }

    if (this.createInFlight) {
      return
    }

    const body = this.toCreateRequest(this.model)
    this.createInFlight = true
    this.cdr.markForCheck()

    this.clients.createClient(body).subscribe({
      next: (response: ClientSecretResponse) => {
        setTimeout(() => this.loadingService.hide())
        this.feedback.success('admin.common.saved')
        this.openSecretDialog(response)
        this.dialogRef?.close(true)
      },
      error: (error: unknown) => {
        setTimeout(() => this.loadingService.hide())
        this.createInFlight = false
        this.cdr.markForCheck()
        this.showClientHttpError(error)
      },
    })
  }

  protected onRepair(): void {
    if (!this.id || !this.isArchiveView || !this.canWrite) return

    const confirmation = this.confirmationService.open({
      title: this.transloco.translate('admin.system.clients.repairConfirm.title'),
      message: this.transloco.translate('admin.system.clients.repairConfirm.message', {
        name: this.model.name ?? this.model.clientId ?? '',
      }),
      icon: {
        show: true,
        name: 'heroicons_outline:exclamation-triangle',
        color: 'warn',
      },
      actions: {
        confirm: {
          show: true,
          label: this.transloco.translate('admin.system.clients.repair'),
          color: 'primary',
        },
        cancel: {
          show: true,
          label: this.transloco.translate('admin.common.cancel'),
        },
      },
      dismissible: true,
    })

    confirmation.onClose.subscribe((result) => {
      if (result !== 'confirmed' || !this.id) return

      setTimeout(() => this.loadingService.show())
      this.clients.repairClient(this.id).subscribe({
        next: () => {
          setTimeout(() => this.loadingService.hide())
          this.feedback.success('admin.system.clients.repaired')
          this.dialogRef?.close(true)
        },
        error: (error: unknown) => {
          setTimeout(() => this.loadingService.hide())
          this.showClientHttpError(error)
        },
      })
    })
  }

  protected onRotateSecret(): void {
    if (!this.id || this.isArchiveView || !this.canWrite) return

    const confirmation = this.confirmationService.open({
      title: this.transloco.translate('admin.system.clients.rotateConfirm.title'),
      message: this.transloco.translate('admin.system.clients.rotateConfirm.message'),
      icon: {
        show: true,
        name: 'heroicons_outline:exclamation-triangle',
        color: 'warn',
      },
      actions: {
        confirm: {
          show: true,
          label: this.transloco.translate('admin.system.clients.rotate'),
          color: 'warn',
        },
        cancel: {
          show: true,
          label: this.transloco.translate('admin.common.cancel'),
        },
      },
      dismissible: true,
    })

    confirmation.onClose.subscribe((result) => {
      if (result !== 'confirmed' || !this.id) return

      setTimeout(() => this.loadingService.show())
      this.clients.rotateClientSecret(this.id).subscribe({
        next: (response: ClientSecretResponse) => {
          setTimeout(() => this.loadingService.hide())
          this.openSecretDialog(response)
        },
        error: (error: unknown) => {
          setTimeout(() => this.loadingService.hide())
          this.showClientHttpError(error)
        },
      })
    })
  }

  protected getById(id: string, isArchiveView: boolean): Observable<ClientFormModel> {
    const source$ = isArchiveView ? this.clients.getArchivedClient(id) : this.clients.getClient(id)
    return source$.pipe(map((response) => this.fromResponse(response)))
  }

  protected create(_data: Partial<ClientFormModel>): Observable<ClientFormModel> {
    throw new Error('Use onSubmit for client create (returns ClientSecretResponse)')
  }

  protected update(id: string, data: Partial<ClientFormModel>): Observable<ClientFormModel> {
    const body = this.toUpdateRequest(data)
    return this.clients.updateClient(id, body).pipe(
      tap(() => this.feedback.success('admin.common.saved')),
      map((response) => this.fromResponse(response)),
    )
  }

  protected delete(id: string): Observable<ClientFormModel> {
    return this.clients.deleteClient(id).pipe(
      tap({
        next: () => this.feedback.success('admin.common.deleted'),
        error: (error: unknown) => this.showClientHttpError(error),
      }),
      map((response) => this.fromResponse(response)),
    )
  }

  protected mapToModel(data: ClientFormModel): Partial<ClientFormModel> {
    return { ...data }
  }

  private fromResponse(data: ClientResponse): ClientFormModel {
    return {
      id: data.id,
      clientId: data.clientId,
      name: data.name,
      redirectUrisText: joinRedirectUris(data.redirectUris),
      requestsPerSecond: Number(data.requestsPerSecond),
      isEnabled: data.isEnabled,
    }
  }

  protected getDeleteTitle(): string {
    return this.transloco.translate('admin.system.clients.deleteTitle')
  }

  protected getDeleteMessage(): string {
    return this.transloco.translate('admin.system.clients.deleteMessage', {
      name: this.model.name ?? this.model.clientId ?? '',
    })
  }

  private syncClientIdFromName(name: string | undefined): void {
    if (this.isEditMode || this.clientIdManuallyEdited) {
      return
    }

    const clientId = slugClientId(name)
    this.applyingClientIdSlug = true
    const control = this.form.get('clientId') as AbstractControl<string> | null
    control?.setValue(clientId, { emitEvent: false })
    this.model = { ...this.model, clientId }
    this.applyingClientIdSlug = false
    this.cdr.markForCheck()
  }

  private toCreateRequest(data: Partial<ClientFormModel>): ClientCreateRequest {
    return {
      clientId: data.clientId!,
      name: data.name!,
      redirectUris: splitRedirectUris(data.redirectUrisText),
      requestsPerSecond: data.requestsPerSecond ?? 1,
      isEnabled: data.isEnabled ?? true,
    }
  }

  private toUpdateRequest(data: Partial<ClientFormModel>): ClientUpdateRequest {
    return {
      clientId: data.clientId ?? null,
      name: data.name ?? null,
      redirectUris: splitRedirectUris(data.redirectUrisText),
      requestsPerSecond: data.requestsPerSecond ?? null,
      isEnabled: data.isEnabled ?? null,
    }
  }

  private showClientHttpError(error: unknown): void {
    if (!(error instanceof HttpErrorResponse) || error.status === 0 || error.status === 403 || error.status >= 500) {
      return
    }
    const body = error.error as { message?: string | string[]; error?: string } | null
    const fromError = typeof body?.error === 'string' ? body.error.trim() : ''
    const message = body?.message
    const fromMessage = Array.isArray(message) ? message.join(', ') : (message ?? '')
    const detail = fromError || fromMessage
    this.messages.add({
      severity: 'error',
      summary: detail || this.transloco.translate('errors.server'),
      life: 5000,
    })
  }

  private openSecretDialog(response: ClientSecretResponse): void {
    const data: ClientSecretDialogData = {
      clientId: response.clientId,
      clientSecret: response.clientSecret,
    }
    this.dialogService.open(ClientSecretDialogComponent, {
      header: this.transloco.translate('admin.system.clients.secretModal.title'),
      width: '32rem',
      breakpoints: {
        '640px': '95vw',
      },
      modal: true,
      dismissableMask: false,
      data,
    })
  }
}
