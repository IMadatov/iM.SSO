import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core'
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco'
import { ClientResponse } from 'app/api'
import { UserService } from 'app/core/user/user.service'
import { BaseTableComponent } from 'app/shared/abstracts'
import { GridComponent, IColumn } from 'app/shared/components/grid'
import { ITableFilterConfig, TableFilterComponent } from 'app/shared/components/table-filter'
import { ButtonModule } from 'primeng/button'
import { DialogService } from 'primeng/dynamicdialog'
import { MessageModule } from 'primeng/message'
import { TagModule } from 'primeng/tag'
import { ClientGridService } from '../common/client-grid.service'
import { ClientFormComponent } from './client-form.component'

/** OAuth application clients: list, search, create/edit dialog. Needs `clients.read`; changes need `clients.manage`. */
@Component({
  selector: 'app-clients-list',
  imports: [GridComponent, TableFilterComponent, ButtonModule, MessageModule, TagModule, TranslocoPipe],
  providers: [ClientGridService, DialogService],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './clients-list.component.html',
})
export class ClientsListComponent extends BaseTableComponent<ClientResponse> {
  private readonly users = inject(UserService)
  private readonly transloco = inject(TranslocoService)

  gridService = inject(ClientGridService)
  formComponent = ClientFormComponent

  protected readonly canRead = computed(() => this.users.hasPermission('clients.read'))
  protected readonly canWrite = computed(() => this.users.hasPermission('clients.manage'))

  filterConfig: ITableFilterConfig = {
    columns: 3,
    showResetButton: true,
    fields: [
      {
        key: 'search',
        type: 'input',
        label: 'admin.system.clients.search',
        placeholder: 'admin.system.clients.searchPlaceholder',
        props: { translate: true },
      },
    ],
  }

  columns: IColumn[] = [
    { field: 'clientId', header: 'admin.system.clients.fields.clientId' },
    { field: 'name', header: 'admin.system.clients.fields.name' },
    { field: 'requestsPerSecond', header: 'admin.system.clients.fields.requestsPerSecond' },
    { field: 'isEnabled', header: 'admin.system.clients.fields.isEnabled', template: 'custom' },
    { field: 'createdAt', header: 'admin.system.clients.fields.createdAt', template: 'date' },
  ]

  protected getItemId(item: ClientResponse): string | undefined {
    return item.id
  }

  protected getEditHeaderKey(): string {
    return this.transloco.translate('admin.system.clients.edit')
  }

  protected getCreateHeaderKey(): string {
    return this.transloco.translate('admin.system.clients.create')
  }
}
