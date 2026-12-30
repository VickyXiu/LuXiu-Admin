/** 配置 --> 装配 Vue 构建，并在本地把同源 API 请求转发到所选环境的后端。 */
import { readFileSync } from 'node:fs'
import { parseEnv } from 'node:util'
import { defineConfig } from 'vite'
import tailwindcss from '@tailwindcss/vite'
import vue from '@vitejs/plugin-vue'
import { shellIcons } from './scripts/shellIcons.ts'
import { apiConfigFiles, resolveApiConfigFile, buildDefines } from './src/config/apiConfigFiles.ts'

/**
 * 从环境文件读取开发或预览服务的监听参数。
 *
 * @param settings 先读取公共 .env，再由对应环境文件覆盖同名字段
 * @param prefix DEV_SERVER 对应 pnpm run dev，PREVIEW_SERVER 对应 pnpm run preview
 * @returns 监听地址、1 至 65535 的端口及严格端口开关。示例为 127.0.0.1、5173、true
 */
function readServerOptions(settings: Record<string, string | undefined>, prefix: 'DEV_SERVER' | 'PREVIEW_SERVER') {
  const host = settings[`${prefix}_HOST`]
  const port = Number(settings[`${prefix}_PORT`])
  const strictPort = settings[`${prefix}_STRICT_PORT`]
  if (!host || !Number.isInteger(port) || port < 1 || port > 65535 || !['true', 'false'].includes(strictPort ?? '')) {
    throw new Error(`请在 public/config 的 env 文件中填写有效的 ${prefix}_HOST、${prefix}_PORT 和 ${prefix}_STRICT_PORT。`)
  }
  return { host, port, strictPort: strictPort === 'true' }
}

export default defineConfig(({ command, mode }) => {
  const plugins = [vue(), tailwindcss(), shellIcons()]
  const environmentFile = resolveApiConfigFile(mode)
  const commonConfig = new URL(`./public/config/${apiConfigFiles.common}`, import.meta.url)
  const proxyConfig = new URL(`./public/config/${environmentFile}`, import.meta.url)
  const settings = { ...parseEnv(readFileSync(commonConfig, 'utf8')), ...parseEnv(readFileSync(proxyConfig, 'utf8')) }
  const define = buildDefines(settings)
  if (command !== 'serve') return { plugins, define }
  // 开发和测试的 Vite 服务需要目标后端地址，例如 http://127.0.0.1:5180。
  // 生产静态预览可以留空。需要使用 Vite 联调后端时再填写目标。
  const target = settings.API_PROXY_TARGET
  if (!target && environmentFile !== apiConfigFiles.prod) {
    throw new Error(`请在 public/config/${environmentFile} 中填写 API_PROXY_TARGET。`)
  }

  const proxy = target ? { '^/health/(live|ready)$': { target, changeOrigin:false }, '/api': { target, changeOrigin: false }, '/hubs/realtime': { target, ws: true, changeOrigin: false } } : undefined
  return {
    plugins,
    define,
    // 条码浏览器入口已是原生 ESM，按需直接加载，避免预构建缓存失效后首次预览返回 504。
    optimizeDeps: { exclude:['bwip-js'] },
    // 启动服务时校验开发和预览两组设置。严格端口为 true 时，端口占用直接报错。
    server: {
      ...readServerOptions(settings, 'DEV_SERVER'),
      proxy,
    },
    preview: { ...readServerOptions(settings, 'PREVIEW_SERVER'), proxy },
  }
})
