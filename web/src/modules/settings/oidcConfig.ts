// 仅在界面校验输入结构。可信来源、发现文档以及签名校验由服务端负责。
export const oidcRequired = ['issuer','clientId','redirectUri','scope']
export const oidcEndpoints = ['authorizeUrl','tokenUrl']
const discovery = ['metadataAddress','jwksUri']
export const oidcFields = [...oidcRequired, 'jwks', ...discovery, ...oidcEndpoints, 'userInfoUrl']
export const oidcFieldsFor = (offline:boolean) => offline ? oidcFields.filter(key=>!discovery.includes(key)) : oidcFields

function endpoint(value:string) {
  try {
    const url = new URL(value)
    return url.protocol === 'https:' && value.startsWith('https://') && !url.username && !url.password &&
      !value.includes('#') && !value.includes('?') && url.hostname.includes('.') &&
      !url.hostname.endsWith('.localhost') && !/^[\d.]+$/.test(url.hostname)
  } catch { return false }
}

const publicMembers = new Set(['kty','use','key_ops','kid','alg','n','e','crv','x','y','x5c','x5t','x5t#S256'])
function publicKey(key:Record<string,unknown>) {
  if (!key || (key.kty !== 'RSA' && key.kty !== 'EC')) return false
  return Object.entries(key).every(([name,value])=>publicMembers.has(name) &&
    (name==='key_ops' || name==='x5c' ? Array.isArray(value) && value.every(v=>typeof v==='string') : typeof value==='string')) &&
    (key.kty==='RSA' ? !!key.n && !!key.e : !!key.crv && !!key.x && !!key.y)
}

export function parseKeySet(text:string) {
  try {
    const value = JSON.parse(text)
    if (value && Object.keys(value).length===1 && Array.isArray(value.keys) && value.keys.length &&
        value.keys.every(publicKey)) return value as {keys:JsonWebKey[]}
  } catch { /* 编辑中的不完整 JSON。 */ }
}

export function oidcConfig(values:Record<string,unknown>): {configJson:string} | {invalid:string; tooLong?:boolean} {
  const offline = !!String(values.jwks ?? '').trim()
  const fields = oidcFieldsFor(offline)
  const config:Record<string,unknown> = {}
  for (const key of fields) {
    const value = String(values[key] ?? '').trim()
    if (!value) {
      if (oidcRequired.includes(key) || (offline && oidcEndpoints.includes(key))) return {invalid:key}
      continue
    }
    if (key==='jwks') {
      const keys = parseKeySet(value)
      if (!keys) return {invalid:key}
      config[key]=keys
    } else if (key==='scope') {
      const scopes = value.split(/\s+/)
      if (!scopes.includes('openid')) return {invalid:key}
      config[key]=scopes.join(' ')
    } else {
      if (key!=='clientId' && !endpoint(value)) return {invalid:key}
      config[key]=value
    }
  }
  const configJson=JSON.stringify(config)
  if (configJson.length>4000) return {invalid:offline?'jwks':'issuer',tooLong:true}
  return {configJson}
}
