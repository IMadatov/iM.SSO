import { toClientCreateRequest, toClientUpdateRequest } from './client-requests'

describe('client request builders', () => {
  it('omits clientId from the create payload', () => {
    const body = toClientCreateRequest({
      name: 'HR Portal',
      redirectUrisText: 'https://hr.example.gov/callback',
      requestsPerSecond: 20,
      isEnabled: true,
      clientId: 'should-not-be-sent',
    })
    expect(body).toEqual({
      name: 'HR Portal',
      redirectUris: ['https://hr.example.gov/callback'],
      requestsPerSecond: 20,
      isEnabled: true,
    })
    expect('clientId' in body).toBeFalse()
  })

  it('omits clientId from the update payload', () => {
    const body = toClientUpdateRequest({
      name: 'HR Portal',
      redirectUrisText: 'https://hr.example.gov/callback',
      requestsPerSecond: 20,
      isEnabled: false,
      clientId: 'imssocid-abc',
    })
    expect('clientId' in body).toBeFalse()
    expect(body.name).toBe('HR Portal')
  })
})
