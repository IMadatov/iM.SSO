import { ChangeDetectionStrategy, Component, inject } from '@angular/core'
import { ReactiveFormsModule } from '@angular/forms'
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco'
import { FormlyModule } from '@ngx-formly/core'
import { ClientResponse } from 'app/api'
import { UserService } from 'app/core/user/user.service'
import { BaseFormComponent } from 'app/shared/abstracts'
import { ButtonModule } from 'primeng/button'
import { EMPTY, Observable } from 'rxjs'

/** Task 3: full create/edit, redirect URIs, rotate secret, and repair. */
@Component({
  selector: 'app-client-form',
  imports: [ReactiveFormsModule, FormlyModule, ButtonModule, TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './client-form.component.html',
})
export class ClientFormComponent extends BaseFormComponent<ClientResponse> {
  private readonly users = inject(UserService)
  private readonly transloco = inject(TranslocoService)

  protected readonly canWrite = this.users.hasPermission('clients.manage')

  protected initFormFields(): void {
    this.fields = []
  }

  protected getById(_id: string, _isArchiveView: boolean): Observable<ClientResponse> {
    return EMPTY
  }

  protected create(_data: Partial<ClientResponse>): Observable<ClientResponse> {
    return EMPTY
  }

  protected update(_id: string, _data: Partial<ClientResponse>): Observable<ClientResponse> {
    return EMPTY
  }

  protected delete(_id: string): Observable<ClientResponse> {
    return EMPTY
  }

  protected mapToModel(data: ClientResponse): Partial<ClientResponse> {
    return data
  }

  protected getDeleteTitle(): string {
    return this.transloco.translate('admin.system.clients.deleteTitle')
  }

  protected getDeleteMessage(): string {
    return this.transloco.translate('admin.system.clients.deleteMessage', {
      name: this.model.name ?? this.model.clientId ?? '',
    })
  }
}