import { slugClientId } from './client-id-slug'

describe('slugClientId', () => {
  it('slugs a display name to lowercase hyphenated id', () => {
    expect(slugClientId('HR Portal')).toBe('hr-portal')
    expect(slugClientId('  One.ID  ')).toBe('one-id')
  })

  it('returns empty for blank or non-ascii-only names', () => {
    expect(slugClientId('')).toBe('')
    expect(slugClientId('   ')).toBe('')
    expect(slugClientId('Министерство')).toBe('')
  })

  it('truncates to 128 characters without a trailing hyphen', () => {
    const name = `${'a'.repeat(127)} extra`
    const slug = slugClientId(name)
    expect(slug.length).toBeLessThanOrEqual(128)
    expect(slug.endsWith('-')).toBeFalse()
  })
})
