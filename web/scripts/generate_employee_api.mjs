/** 工具 --> 从本地 Springdoc JSON 生成现有人员接口的前端类型。 */
import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const base = '/api/tenant/users'
const operations = [
  ['employeeAccountList', 'get', '', '200'],
  ['employeeAccountGet', 'get', '/{id}', '200'],
  ['employeeAccountCreate', 'post', '', '201'],
  ['employeeAccountEdit', 'patch', '/{id}', '200'],
  ['employeeAccountStatus', 'put', '/{id}/status', '200'],
  ['employeeAccountReset', 'post', '/{id}/reset', '200'],
  ['employeeAccountAssign', 'put', '/{id}/assignments', '200'],
  ['employeeAccountTransfer', 'post', '/batch-transfer', '200'],
  ['employeeAccountUnlock', 'post', '/{id}/unlock', '204'],
  ['employeeAccountSessions', 'get', '/{id}/sessions', '200'],
  ['employeeAccountRevokeAll', 'delete', '/{id}/sessions', '204'],
  ['employeeAccountRevoke', 'delete', '/{id}/sessions/{session}', '204'],
]

const referencePrefix = '#/components/schemas/'
const publicTarget = fileURLToPath(new URL('../src/modules/organization/pages/employeeAccount.generated.ts', import.meta.url))

/** 解析对象字段，按稳定顺序输出并保留 OpenAPI 的必填约束。 */
export function recordEntries(properties, required, render) {
  return Object.keys(properties).sort().map((key) =>
    JSON.stringify(key) + (required.includes(key) ? '' : '?') + ': ' + render(properties[key]),
  )
}

/** 转换本接口使用的 JSON Schema 结构，并追踪实际用到的组件。 */
export function renderer(models, references, catalog = 'EmployeeSchemas') {
  function render(schema) {
    if (!schema) throw new Error('接口缺少 JSON Schema')
    if (schema.$ref) {
      const name = schema.$ref.slice(referencePrefix.length)
      if (!schema.$ref.startsWith(referencePrefix) || !Object.hasOwn(models, name)) {
        throw new Error('无法解析组件：' + schema.$ref)
      }
      references.add(name)
      return catalog + '[' + JSON.stringify(name) + ']'
    }
    const types = Array.isArray(schema.type) ? schema.type : [schema.type]
    const nullable = types.includes('null') || schema.nullable
    const type = types.find((value) => value !== 'null')
    if (Array.isArray(schema.enum)) {
      return [...new Set([...schema.enum.map((value) => JSON.stringify(value)), ...(nullable ? ['null'] : [])])].join(' | ')
    }
    const combination = schema.oneOf ?? schema.anyOf ?? schema.allOf
    if (combination) {
      const separator = schema.allOf ? ' & ' : ' | '
      const combined = combination.map(render).join(separator)
      return nullable ? '(' + combined + ') | null' : combined
    }
    let output
    if (type === 'array' || schema.items) {
      output = 'Array<' + render(schema.items) + '>'
    } else if (type === 'integer' || type === 'number') {
      output = 'number'
    } else if (type === 'object' || schema.properties) {
      const entries = recordEntries(schema.properties ?? {}, schema.required ?? [], render)
      if (schema.additionalProperties) {
        entries.push('[key: string]: ' + (schema.additionalProperties === true ? 'unknown' : render(schema.additionalProperties)))
      }
      output = entries.length ? '{ ' + entries.join('; ') + ' }' : 'Record<string, unknown>'
    } else if (type === 'string' || type === 'boolean' || type === 'null') {
      output = type
    } else {
      output = 'unknown'
    }
    return nullable && output !== 'null' ? output + ' | null' : output
  }
  return render
}

/** 从明确的方法、路径和 HTTP 状态提取浏览器实际使用的输入及响应。 */
export function renderEmployeeTypes(document) {
  const models = document.components?.schemas ?? {}
  const references = new Set()
  const render = renderer(models, references)
  const lines = operations.map(([id, method, path, status]) => {
    const operation = document.paths?.[base + path]?.[method]
    if (operation?.operationId !== id) throw new Error('人员接口文档缺少操作：' + id)
    const response = operation.responses?.[status]
    if (!response) throw new Error(id + ' 缺少 HTTP ' + status + ' 响应')
    const item = status === '204' ? 'void' : render(response.content?.['application/json']?.schema?.properties?.data)
    if (item === 'unknown') throw new Error(id + ' 的响应缺少明确类型')
    const fields = ['response: ' + item]
    if (operation.requestBody) {
      const body = render(operation.requestBody.content?.['application/json']?.schema)
      if (body === 'unknown' || body === 'Record<string, unknown>') {
        throw new Error(id + ' 的请求缺少明确类型')
      }
      fields.push('body: ' + body)
    }
    for (const target of ['path', 'query']) {
      const parameters = (operation.parameters ?? []).filter((param) => param.in === target)
      if (!parameters.length) continue
      const properties = Object.fromEntries(parameters.map((param) => [param.name, param.schema]))
      const required = parameters.filter((param) => param.required).map((param) => param.name)
      fields.push(target + ': { ' + recordEntries(properties, required, render).join('; ') + ' }')
    }
    const error = operation.responses?.['400']?.content?.['application/json']?.schema
    if (error) fields.push('error: ' + render(error))
    return '  ' + id + ': { ' + fields.join('; ') + ' }'
  })
  const generatedSchemas = new Map()
  for (const name of references) generatedSchemas.set(name, render(models[name]))
  return [
    '/** 生成文件 --> pnpm run generate:employee-api <Springdoc JSON>。手动改动请提交到对应 Java 接口模型。 */',
    '',
    'interface EmployeeSchemas {',
    ...[...generatedSchemas].sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))
      .map(([key, schema]) => '  ' + JSON.stringify(key) + ': ' + schema),
    '}',
    '',
    'export interface EmployeeOperations {',
    ...lines,
    '}',
    '',
  ].join('\n')
}

/** 允许将生成结果写入临时路径预览，也可以直接检查已保存的类型。 */
async function main() {
  const { values, positionals } = parseArgs({
    allowPositionals: true,
    options: { check: { type: 'boolean' }, output: { type: 'string' } },
  })
  if (positionals.length !== 1) {
    throw new Error('用法：pnpm run generate:employee-api <Springdoc JSON 文件> [--output <预览路径>] [--check]')
  }
  const document = JSON.parse(await readFile(resolve(positionals[0]), 'utf8'))
  const target = values.output ? resolve(values.output) : publicTarget
  const generated = renderEmployeeTypes(document)
  if (values.check) {
    const existing = (await readFile(target, 'utf8')).replaceAll('\r\n', '\n')
    if (existing !== generated) throw new Error('人员接口类型与当前 Springdoc 契约不一致')
    console.log('人员接口类型与 Springdoc 契约一致。')
  } else {
    await writeFile(target, generated, 'utf8')
    console.log('人员接口类型已生成：' + target)
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main().catch((problem) => {
    console.error(problem.message)
    process.exitCode = 1
  })
}
