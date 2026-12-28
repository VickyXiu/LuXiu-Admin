import createDOMPurify from 'dompurify'

const purifier = createDOMPurify(window)
const allowed = 'p br strong b em i u s h1 h2 h3 h4 ul ol li blockquote pre code table thead tbody tr th td hr a span div strike'.split(' ')
const discard = 'script style template iframe object embed noscript textarea title select button audio video svg math'.split(' ')
const blocks = new Set('p h1 h2 h3 h4 li blockquote pre tr hr'.split(' '))

export function isRichText(format?: string) {
  return format === 'HTML'
}

export function validLink(value: string) {
  if (!/^(?:https?:\/\/|mailto:)[^\s\\]+$/i.test(value) || /[\u0000-\u001f\u007f]/.test(value)) return false
  try {
    const url = new URL(value)
    return url.protocol === 'mailto:' ? !!url.pathname : !!url.hostname
  } catch { return false }
}

purifier.addHook('uponSanitizeAttribute', (node, attr) => {
  if (attr.attrName === 'style' && /^(div|p|h[1-4])$/.test(node.localName)) {
    const align = (node as HTMLElement).style.textAlign
    if (/^(left|center|right)$/.test(align)) {
      attr.attrValue = `text-align: ${align};`
      return
    }
  }
  attr.keepAttr = node.localName === 'a' && attr.attrName === 'href' && validLink(attr.attrValue)
})

purifier.addHook('afterSanitizeAttributes', node => {
  if (node.localName === 'a' && node.hasAttribute('href')) {
    node.setAttribute('target', '_blank')
    node.setAttribute('rel', 'noopener noreferrer')
  }
})

function clean(source: string) {
  const fragment = purifier.sanitize(source, {
    ALLOWED_TAGS: allowed, ALLOWED_ATTR: ['href', 'style'],
    ALLOWED_NAMESPACES: ['http://www.w3.org/1999/xhtml'],
    ADD_FORBID_CONTENTS: discard, ALLOW_DATA_ATTR: false, ALLOW_ARIA_ATTR: false,
    RETURN_DOM_FRAGMENT: true, FORCE_BODY: true,
  }) ?? document.createDocumentFragment()
  // Normalize paste aliases and unwrap rejected links without reparsing any HTML.
  for (const node of fragment.querySelectorAll('div, strike, a:not([href])')) {
    if (node.localName === 'a') {
      node.replaceWith(...node.childNodes)
      continue
    }
    const block = document.createElement(node.localName === 'div' ? 'p' : 's')
    if (node.hasAttribute('style')) block.style.textAlign = (node as HTMLElement).style.textAlign
    block.append(...node.childNodes)
    node.replaceWith(block)
  }
  return fragment
}

export function sanitizeHtml(source: string) {
  const output = document.createElement('div')
  output.append(clean(source))
  return output.innerHTML
}

export function htmlToText(source: string) {
  let text = ''
  function visit(node: Node) {
    if (node.nodeType === Node.TEXT_NODE) text += node.textContent
    else {
      const tag = (node as Element).localName
      if (tag === 'br') text += '\n'
      if (blocks.has(tag) && text && !text.endsWith('\n')) text += '\n'
      for (const child of node.childNodes) visit(child)
      if (blocks.has(tag) && !text.endsWith('\n')) text += '\n'
    }
  }
  const root = clean(source)
  visit(root)
  return root.lastElementChild && blocks.has(root.lastElementChild.localName) && root.lastChild === root.lastElementChild
    ? text.replace(/\n$/, '') : text
}

export function textToHtml(text: string) {
  const node = document.createElement('div')
  node.textContent = text
  return node.innerHTML.replace(/\r\n?|\n/g, '<br>')
}
