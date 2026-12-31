/** 构建校验 --> 界面目录使用种子同步可识别的单行单引号格式。 */
import { readdir, readFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import { join, relative } from 'node:path'

const src = fileURLToPath(new URL('../src', import.meta.url))
const errors = []

async function readCatalog(file) {
  const catalog = await readFile(join(src, 'modules/configuration/model', file), 'utf8')
  const entries = new Map()
  for (const match of catalog.matchAll(/'([\w.-]+)'[ \t]*:[ \t]*'([^'\r\n]*)'(?=\s*[,}])/g)) {
    const [, key, value] = match
    if (entries.has(key)) errors.push(`${file} 重复翻译键 ${key}`)
    if (key.length > 160 || !/^\w+(?:[.-]\w+)+$/.test(key)) errors.push(`${file} 无效翻译键 ${key}`)
    if (value !== value.trim()) errors.push(`${file} 文案首尾有空白 ${key}`)
    if (!value.trim()) errors.push(`${file} 文案为空 ${key}`)
    entries.set(key, (value.match(/\{[\w.-]+\}/g) ?? []).sort().join(' '))
  }
  return entries
}

const defaults = await readCatalog('localeTexts.ts')
const english = await readCatalog('englishFallbacks.ts')
for (const key of new Set([...defaults.keys(), ...english.keys()])) {
  if (!defaults.has(key) || !english.has(key)) errors.push(`双语目录缺少对应文案 ${key}`)
  else if (defaults.get(key) !== english.get(key)) errors.push(`双语占位符不一致 ${key}`)
}

/** 扫描业务路由和静态翻译调用，动态生成的业务键由模块自行校验。 */
async function inspect(folder) {
  for (const item of await readdir(folder, { withFileTypes: true })) {
    const path = join(folder, item.name)
    if (item.isDirectory()) await inspect(path)
    else if (/\.(vue|ts)$/.test(item.name)) {
      const source = await readFile(path, 'utf8')
      const refs = /(?:\bt\(\s*'([\w.-]+)'(?=\s*[,)]|\s*\?))|(?:\b(?:titleKey|groupKey)\s*:\s*'([\w.-]+)')/g
      for (const match of source.matchAll(refs)) {
        const key = match[1] ?? match[2]
        if (!defaults.has(key)) errors.push(`${relative(src, path)} 缺少默认文案 ${key}`)
      }
    }
  }
}

await inspect(src)
if (errors.length) {
  console.error(errors.join('\n'))
  process.exitCode = 1
}
