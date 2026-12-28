import { defineComponent, h, type Component, type VNode } from 'vue'

const shapes = new Set(['path','rect','ellipse','circle','line','polyline','polygon','g'])
const attributes = new Set([
  'd','points','x','y','x1','x2','y1','y2','width','height','rx','ry','cx','cy','r','transform',
  'fill','fill-rule','fill-opacity','opacity','stroke','stroke-width','stroke-linecap','stroke-linejoin',
  'stroke-dasharray','stroke-dashoffset','stroke-opacity','stroke-miterlimit','vector-effect',
])

// Rebuild only known geometry with Vue. Never insert file contents as HTML.
function parseShape(node: Element, root = false): () => VNode {
  if (root ? node.tagName !== 'svg' : !shapes.has(node.tagName)) throw new Error('Unsupported SVG element')
  const props: Record<string,string> = {}
  for (const {name,value} of Array.from(node.attributes)) {
    if (root && ['xmlns','xmlns:xlink','viewBox','width','height'].includes(name)) continue
    if (!attributes.has(name) || !/^[a-z0-9.,#%()+\s-]+$/i.test(value) || /url\s*\(/i.test(value)) {
      throw new Error('Unsupported SVG attribute')
    }
    props[name] = value
  }
  if (root) {
    const box = node.getAttribute('viewBox')?.trim().split(/[\s,]+/).map(Number)
      ?? [0,0,Number(node.getAttribute('width')),Number(node.getAttribute('height'))]
    if (box.length !== 4 || !box.every(Number.isFinite) || box[2] <= 0 || box[3] <= 0) throw new Error('Invalid viewBox')
    props.viewBox = box.join(' ')
    props.width = props.height = '1em'
    props.fill ??= 'currentColor'
  }
  const children = Array.from(node.children).filter(child => child.tagName !== 'title' && child.tagName !== 'desc')
    .map(child => parseShape(child))
  return () => h(node.tagName, props, children.map(render => render()))
}

export function scanCustomIcons(files: Record<string,string>) {
  const registered = new Map<string,Component>()
  for (const [path,source] of Object.entries(files)) {
    const name = path.match(/(?:^|\/)([\p{L}\p{N}_.-]+)\.svg$/u)?.[1]
    if (!name || /<!DOCTYPE|<!ENTITY|<\?xml-stylesheet/i.test(source)) continue
    try {
      const root = new DOMParser().parseFromString(source, 'image/svg+xml').documentElement
      registered.set('custom:'+name, defineComponent({ render: parseShape(root,true) }))
    } catch {
      // A single unsupported file must not prevent other icons from loading.
    }
  }
  return registered
}

export const customIcons = scanCustomIcons(import.meta.glob<string>('../../assets/icons/custom/*.svg', {
  query:'?raw', import:'default', eager:true,
}))
