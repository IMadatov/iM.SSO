import { inject, Injectable } from '@angular/core'
import { AdminClientsService, ClientResponse, TableQueryRequest } from 'app/api'
import { GridResponse } from 'app/shared'
import { GridService } from 'app/shared/components/grid/common/grid.service'
import { TableQueryDTO } from 'app/shared/services/base-crud.service'
import { toTableQuery } from 'app/shared/utils/table-query'
import { map, Observable } from 'rxjs'

@Injectable()
export class ClientGridService extends GridService<ClientResponse> {
  private readonly api = inject(AdminClientsService)

  override getAllData(params: TableQueryDTO, isArchiveView: boolean): Observable<GridResponse<ClientResponse>> {
    const body = toTableQuery(params) as TableQueryRequest
    const request$ = isArchiveView ? this.api.paginateArchivedClients(body) : this.api.paginateClients(body)
    return request$.pipe(
      map((response) => ({
        count: Number(response.count ?? 0),
        data: Array.isArray(response.data) ? response.data : [],
      })),
    )
  }
}
