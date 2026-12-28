export function webAddress(value?: string | null) {
  if (!value || /[\s\\\x00-\x1f\x7f]/.test(value)) return
  const authority = /^https?:\/\/([^/?#]+)/i.exec(value)?.[1]
  if (!authority || authority.includes('@')) return
  try {
    const target = new URL(value)
    if (target.protocol === 'https:') return value
    // 与服务端对齐，HTTP 仅接受这两个字面主机，避免 URL 自动把 127.1 等缩写归一化。
    if (target.protocol === 'http:' && /^(?:localhost|127\.0\.0\.1)(?::\d+)?$/i.test(authority)) return value
  } catch { /* Invalid address. */ }
}
