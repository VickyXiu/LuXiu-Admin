/** 配置文件 --> 集中定义 Vite 代理与浏览器运行配置使用的文件名。 */
export const apiConfigFiles = {
  // 必须随静态资源交付。共有页面参数由所有环境先读取，例如默认分页大小。
  common: '.env',
  // 开发环境覆盖文件。pnpm run dev 默认读取此文件。
  dev: '.env.dev',
  // 测试环境覆盖文件。使用 --mode test 时读取。
  test: '.env.test',
  // 生产环境覆盖文件。pnpm run build 默认读取，部署时可覆盖公共配置。
  prod: '.env.prod',
} as const

/** 将项目模式及 Vite 的默认模式映射到同一份环境文件，供构建、代理和页面启动使用。 */
export function resolveApiConfigFile(mode: string, invalidMode?: (mode: string) => string) {
  switch (mode) {
    case 'dev':
    case 'development':
      return apiConfigFiles.dev
    case 'test':
      return apiConfigFiles.test
    case 'prod':
    case 'production':
      return apiConfigFiles.prod
    default:
      // 构建工具没有界面语言，浏览器入口传入当前译文。
      throw new Error(invalidMode?.(mode) ?? `Unsupported frontend mode "${mode}". Use dev, test or prod.`)
  }
}

/** 构建和单测使用同一套前端计时配置。 */
export function buildDefines(settings: Record<string, string | undefined>) {
  function duration(key: string, unit = 1) {
    const value = Number(settings[key])
    if (!Number.isSafeInteger(value) || value < 1 || value * unit > 2147483647)
      throw new Error('Invalid public/config setting: ' + key)
    return value
  }
  const define = {
    __LUXIU_CONFIG_LOAD_TIMEOUT_MS__: duration('CONFIG_LOAD_TIMEOUT_MS'),
    __LUXIU_NOTIFICATION_POLL_MS__: duration('NOTIFICATION_POLL_MS'),
    __LUXIU_PENDING_SNOOZE_MS__: duration('PENDING_SNOOZE_MS'),
    __LUXIU_RECONNECT_INITIAL_MS__: duration('RECONNECT_INITIAL_MS'),
    __LUXIU_HUB_RECONNECT_MAX_MS__: duration('HUB_RECONNECT_MAX_MS'),
    __LUXIU_SSE_RECONNECT_MAX_MS__: duration('SSE_RECONNECT_MAX_MS'),
    __LUXIU_METRICS_REFRESH_SECONDS__: duration('METRICS_REFRESH_SECONDS', 1000),
  }
  if (define.__LUXIU_RECONNECT_INITIAL_MS__ > Math.min(define.__LUXIU_HUB_RECONNECT_MAX_MS__, define.__LUXIU_SSE_RECONNECT_MAX_MS__))
    throw new Error('RECONNECT_INITIAL_MS exceeds reconnect maximum')
  return define
}
