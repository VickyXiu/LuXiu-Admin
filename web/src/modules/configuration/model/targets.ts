import type { Realm } from '../../../utils/apiClient'

import { webAddress as externalTarget } from '../../../utils/webAddress'
export { externalTarget }

export function internalTarget(realm: Realm, path?: string | null) {
  if (!path?.startsWith('/' + realm + '/') || !/^\/[pt](?:\/[A-Za-z0-9_-]+)+$/.test(path)) return
  if (/^\/[pt]\/(?:login|external)(?:\/|$)/.test(path)) return
  return path
}

export function openExternal(url: string) {
  const target = externalTarget(url)
  if (target) window.open(target, '_blank', 'noopener,noreferrer')
}
