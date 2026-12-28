/** 配置 --> 使用项目的 Vue 编译插件，在独立 DOM 中运行组件和路由测试。 */
import vue from '@vitejs/plugin-vue'
import { shellIcons } from './scripts/shellIcons.ts'
import { loadEnv } from 'vite'
import { buildDefines } from './src/config/apiConfigFiles.ts'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  // 编译测试导入的 Vue 单文件组件，例如列表、对话框和路由入口。
  plugins: [vue(), shellIcons()],
  // 沿用构建时的计时配置，超时测试可独立缩短等待。
  define: buildDefines(loadEnv('test', './public/config', ['CONFIG_LOAD_', 'NOTIFICATION_', 'PENDING_', 'RECONNECT_', 'HUB_', 'SSE_', 'METRICS_'])),
  test: {
    // 供挂载组件和模拟浏览器交互的测试使用。
    environment: 'jsdom',
    // 配色、整体密度和卡片选择列回归需要读取实际样式。
    css: { include: [/(?:palettes|base|records|el-table)\.css(?:\?|$)/] },
    // 只收集 tests 目录内的测试文件。新增用例示例 tests/apiClientConfig.test.ts。
    include: ['tests/**/*.test.ts'],
    // 建议开启。还原 vi.spyOn 替换的方法，避免一个用例影响其他用例。
    restoreMocks: true,
    // 建议开启。还原 vi.stubGlobal 替换的全局值，例如测试中的 fetch。
    unstubGlobals: true,
  },
})
