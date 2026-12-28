import type { RouteLocationNormalized } from 'vue-router'

// 只处理有统一端对应入口的历史地址，未知路径不剥掉身份前缀后盲跳。
const paths = new Map(Object.entries({
  '/p/login':'/login', '/t/login':'/login', '/p/overview':'/home', '/t/home':'/home',
  '/p/tenants':'/tenants', '/p/tenant-packages':'/tenant-packages', '/p/storage-configs':'/storage-configs',
  '/p/report-datasets':'/report-datasets', '/p/tenant-settings':'/parameters',
  '/p/languages':'/languages', '/p/menus':'/menus', '/t/menus':'/menus',
  '/p/operations/structure':'/ops-schema', '/t/logs/correlation':'/audit-logs',
  '/p/open-api/settings':'/open-api/settings',
  '/p/logs/runtime':'/runtime-logs', '/p/logs/correlation':'/audit-logs',
  '/p/interface-documentation':'/interface-docs', '/p/operations/online-users':'/online-users',
  '/p/operations/tasks':'/ops-tasks', '/p/operations/cache':'/cache-monitor',
  '/p/operations/server-metrics':'/ops-monitor', '/p/operations/instances':'/ops-monitor',
  '/p/devtools/codegen':'/devtools/codegen', '/p/devtools/form-builder':'/devtools/form-builder',
  '/t/users':'/users', '/t/depts':'/orgs', '/t/positions':'/positions', '/t/roles':'/roles',
  '/t/dictionaries':'/dicts', '/t/parameters':'/parameters',
  '/t/notices':'/notices', '/t/files':'/files', '/t/reports':'/reports', '/t/print-templates':'/print-templates',
}))
for (const realm of ['/p','/t']) {
  for (const path of ['/account','/messages','/open-api/apps']) paths.set(realm + path, path)
  paths.set(realm + '/open-api/call-records', '/open-api/calls')
}

export function personalNoticeLink(to: Pick<RouteLocationNormalized, 'query' | 'hash'>, id?: string) {
  const { detail, ...query } = to.query
  return { path:'/messages', query:{ ...query, category:'NOTICE', detail:id ?? detail }, hash:to.hash }
}

export function legacyLink(to: RouteLocationNormalized) {
  const path = to.path.replace(/\/$/, '')
  const go = (target:string, extra:Record<string,string> = {}) =>
    ({ path:target, query:{ ...to.query, ...extra }, hash:to.hash, replace:true })
  const direct = paths.get(path)
  if (direct) return go(direct)
  if (path === '/t/inbox/notices') return { ...personalNoticeLink(to), replace:true }
  const notice = path.match(/^\/t\/(?:inbox\/)?notices\/(\d+)$/)
  if (notice) return path.startsWith('/t/inbox/') ? { ...personalNoticeLink(to, notice[1]), replace:true } : go('/notices', { detail:notice[1] })
  const dict = path.match(/^\/t\/dictionaries\/(\d+)\/items$/)
  if (dict) return go('/dicts/' + dict[1] + '/items')
  const record = path.match(/^\/(?:p\/(tenants)|t\/(roles|users))\/(\d+)$/)
  if (record) return go('/' + (record[1] || record[2]), { detail:record[3] })
  const create = path.match(/^\/(?:p\/(tenants)|t\/(roles|notices))\/new$/)
  if (create) return go('/' + (create[1] || create[2]), { action:'new' })
  const log = path.match(/^\/[pt]\/logs\/(login|operations)$/)
  if (log) return go('/audit-logs', { logType:log[1] === 'login' ? 'LOGIN' : 'OPERATION' })
  const report = path.match(/^\/t\/reports\/(\d+)\/view$/)
  if (report) return go('/reports', { reportId:report[1] })
  const app = path.match(/^\/[pt]\/open-api\/apps\/(\d+)$/)
  if (app) return go('/open-api/apps', { detail:app[1] })
}
