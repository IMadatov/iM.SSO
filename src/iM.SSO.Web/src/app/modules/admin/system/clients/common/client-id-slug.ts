const CLIENT_ID_MAX_LENGTH = 128

/** Slug a display name into an OAuth clientId (lowercase ASCII, hyphens, max 128). */
export function slugClientId(name: string | undefined): string {
  const slug = (name ?? '')
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')

  if (slug.length <= CLIENT_ID_MAX_LENGTH) {
    return slug
  }

  return slug.slice(0, CLIENT_ID_MAX_LENGTH).replace(/-+$/g, '')
}
