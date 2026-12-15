import { inject, Injectable } from '@angular/core'
import { AdminRolesService, RoleResponse, TableQueryRequest } from 'app/api'
import { GridResponse } from 'app/shared'
import { GridService } from 'app/shared/components/grid/common/grid.service'
import { TableQueryDTO } from 'app/shared/services/base-crud.service'
import { toTableQuery } from 'app/shared/utils/table-query'
import { map, Observable } from 'rxjs'

@Injectable()
export class RoleGridService extends GridService<RoleResponse> {
  private readonly api = inject(AdminRolesService)

  override getAllData(params: TableQueryDTO, isArchiveView: boolean): Observable<GridResponse<RoleResponse>> {
    const body = toTableQuery(params) as TableQueryRequest
    const request$ = isArchiveView ? this.api.paginateArchivedRoles(body) : this.api.paginateRoles(body)
    return request$.pipe(
      map((response) => ({
        count: Number(response.count ?? 0),
        data: Array.isArray(response.data) ? response.data : [],
      })),
    )
  }
}
