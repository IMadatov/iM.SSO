import { ClientCreateRequest, ClientUpdateRequest } from 'app/api'

export type ClientFormRequestModel = {
  clientId?: string
  name?: string
  redirectUrisText?: string
  requestsPerSecond?: number
  isEnabled?: boolean
}

export function splitRedirectUris(text: string | undefined): string[] {
  if (!text?.trim()) return []
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

export function joinRedirectUris(uris: string[] | undefined): string {
  return (uris ?? []).join('\n')
}

export function toClientCreateRequest(data: Partial<ClientFormRequestModel>): ClientCreateRequest {
  return {
    name: data.name!,
    redirectUris: splitRedirectUris(data.redirectUrisText),
    requestsPerSecond: data.requestsPerSecond ?? 1,
    isEnabled: data.isEnabled ?? true,
  }
}

export function toClientUpdateRequest(data: Partial<ClientFormRequestModel>): ClientUpdateRequest {
  return {
    name: data.name ?? null,
    redirectUris: splitRedirectUris(data.redirectUrisText),
    requestsPerSecond: data.requestsPerSecond ?? null,
    isEnabled: data.isEnabled ?? null,
  }
}
