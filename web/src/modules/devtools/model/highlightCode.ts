import hljs from 'highlight.js/lib/core'
import csharp from 'highlight.js/lib/languages/csharp'
import xml from 'highlight.js/lib/languages/xml'
import typescript from 'highlight.js/lib/languages/typescript'
import javascript from 'highlight.js/lib/languages/javascript'
import json from 'highlight.js/lib/languages/json'
import sql from 'highlight.js/lib/languages/sql'
import css from 'highlight.js/lib/languages/css'
import plaintext from 'highlight.js/lib/languages/plaintext'
import type { PreviewFile } from '../composables/useCodePreview'

for (const [name, grammar] of Object.entries({ csharp, xml, typescript, javascript, json, sql, css, plaintext })) {
  hljs.registerLanguage(name, grammar)
}
hljs.registerAliases(['vue', 'csproj'], { languageName: 'xml' })

export function highlightCode(file: PreviewFile) {
  const language = [file.language, file.path.split('.').pop()].find(name => name && hljs.getLanguage(name)) || 'plaintext'
  const label = language.toLowerCase() === 'vue' ? 'Vue' : hljs.getLanguage(language)?.name || language
  return { label, html: hljs.highlight(file.content, { language, ignoreIllegals: true }).value }
}
