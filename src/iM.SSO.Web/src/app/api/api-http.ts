import { HttpClient, HttpContext, HttpHeaders, HttpParams } from '@angular/common/http'
import { SKIP_AUTH, SKIP_ERROR_TOAST } from 'app/core/http/http-context'
import { environment } from 'environments/environment'
import { Observable } from 'rxjs'

type ApiHttpOptions = {
  url: string
  method: string
  params?: Record<string, unknown>
  data?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
  responseType?: 'arraybuffer' | 'blob' | 'json' | 'text'
}

const PUBLIC_AUTH =
  /^\/api\/auth\/(sign-in|refresh|sign-in-with-token|sign-out|forgot-password|reset-password)(?:\?|$)/

/**
 * Orval Angular mutator. OpenAPI paths are `/api/...`; `environment.apiUrl` may end with `/api`.
 * Public auth routes get {@link SKIP_AUTH} / {@link SKIP_ERROR_TOAST} so the auth interceptor
 * does not refresh-loop on login/refresh.
 */
export function apiHttp<T>(options: ApiHttpOptions, http: HttpClient): Observable<T> {
  const configured = environment.apiUrl.replace(/\/+$/, '')
  const path = options.url.startsWith('/') ? options.url : `/${options.url}`
  const base =
    configured.endsWith('/api') && path.startsWith('/api')
      ? configured.slice(0, -'/api'.length) || configured
      : configured
  const url = `${base}${path}`

  let params = new HttpParams()
  if (options.params) {
    for (const [key, value] of Object.entries(options.params)) {
      if (value === undefined || value === null) continue
      if (Array.isArray(value)) {
        for (const item of value) params = params.append(key, String(item))
      } else {
        params = params.set(key, String(value))
      }
    }
  }

  let headers = options.headers ? new HttpHeaders(options.headers) : new HttpHeaders()
  const context = new HttpContext()
  if (PUBLIC_AUTH.test(path)) {
    context.set(SKIP_AUTH, true)
    context.set(SKIP_ERROR_TOAST, true)
  }

  return http.request<T>(options.method, url, {
    body: options.data,
    headers,
    params,
    responseType: (options.responseType ?? 'json') as 'json',
    context,
  })
}

export default apiHttp
