import { inject, Injectable } from '@angular/core'
import { AdminOperatorsService, AdminResponse, TableQueryRequest } from 'app/api'
import { GridResponse } from 'app/shared'
import { GridService } from 'app/shared/components/grid/common/grid.service'
import { TableQueryDTO } from 'app/shared/services/base-crud.service'
import { toTableQuery } from 'app/shared/utils/table-query'
import { map, Observable } from 'rxjs'

@Injectable()
export class AdminGridService extends GridService<AdminResponse> {
  private readonly api = inject(AdminOperatorsService)

  override getAllData(params: TableQueryDTO, isArchiveView: boolean): Observable<GridResponse<AdminResponse>> {
    const body = toTableQuery(params, ['isBlocked']) as TableQueryRequest
    const request$ = isArchiveView ? this.api.paginateArchivedAdmins(body) : this.api.paginateAdmins(body)
    return request$.pipe(
      map((response) => ({
        count: Number(response.count ?? 0),
        data: Array.isArray(response.data) ? response.data : [],
      })),
    )
  }
}
