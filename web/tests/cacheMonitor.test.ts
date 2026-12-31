import { expect, it } from 'vitest'
import { ttl, ratioLabel } from '../src/modules/operations/model/monitorFormat'
import { t } from '../src/modules/configuration/composables/localeStore'

it('缓存时长和命中率区分零值、永久、已过期与缺失值', () => {
  expect(ttl(-1)).toBe(t('common.permanent'))
  expect(ttl(-2)).toBe(t('operations.cache.expired'))
  expect(ttl(0)).toBe(t('operations.seconds', { count: 0 }))
  expect(ttl(75)).toBe('00:01:15')
  expect(ratioLabel(null)).toBe('—')
  expect(ratioLabel(0)).toBe('0%')
})
