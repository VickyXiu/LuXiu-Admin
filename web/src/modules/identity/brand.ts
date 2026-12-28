export function brandTitle(title?: string | null, siteTitle?: string | null) {
  return title?.trim() || siteTitle?.trim() || 'LuXiu'
}
