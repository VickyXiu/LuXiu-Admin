import jquery from 'jquery/dist/jquery.min.js?url'
import barcode from 'jsbarcode/dist/JsBarcode.all.min.js?url'
import colors from '@claviska/jquery-minicolors/jquery.minicolors.min.js?url'
import colorStyles from '@claviska/jquery-minicolors/jquery.minicolors.css?inline'
import bwip from 'bwip-js/browser'
import bundle from 'vue-plugin-hiprint/dist/vue-plugin-hiprint.js?raw'
import printStyles from 'vue-plugin-hiprint/dist/print-lock.css?inline'
import styles from '../styles/printFrame.css?inline'
import { isEnglish, localeState, t } from '../../configuration/composables/messageStore'
import type { Layout, toolsFor } from './layout'

export interface Template {
  getJson(): Layout
  getHtml(data: object): { 0: HTMLElement }
  design(target: string, options: { grid: boolean }): void
  editingPanel: { index:number }
  update(layout: Layout, active:number): void
  clear(): void
  zoom(scale: number): void
  setPaper(width: number, height: number): void
  setFields(fields: object[]): void
}
type Toolbox = ReturnType<typeof toolsFor>
interface Manager {
  removePrintElementTypes(name: string): void
  addPrintElementTypes(name: string, groups: object[]): void
}
interface Hiprint {
  init(config: object): void
  PrintTemplate: new (options: object) => Template
  PrintElementTypeGroup: new (name: string, items: object[]) => object
  PrintElementTypeManager: { buildByHtml(items: unknown): void }
}
interface FrameWindow extends Window {
  'vue-plugin-hiprint': { hiprint: Hiprint; disAutoConnect(): void }
  jQuery(selector: string): unknown
  JSON: JSON
}

function script(doc: Document, url: string, nonce:string) {
  return new Promise<void>((resolve, reject) => {
    const el = doc.createElement('script')
    el.nonce = nonce
    el.src = url
    el.onload = () => resolve()
    el.onerror = () => reject(new Error(t('printing.loadFailed')))
    doc.head.append(el)
  })
}

// The UMD build binds jQuery, shortcuts and styles to its own window. Never load
// it into the workspace document or provide a socket.io transport.
export async function createEngine(frame: HTMLIFrameElement, nonce: string) {
  const win = frame.contentWindow as FrameWindow
  const doc = win.document
  Object.assign(win, { io: {}, 'bwip-js': bwip })
  await script(doc, jquery, nonce)
  await Promise.all([script(doc, barcode, nonce), script(doc, colors, nonce)])
  // 0.0.62 evaluates page-number templates as JavaScript, even with no elements.
  // Keep CSP eval-free: substitute just the two documented counters as plain text.
  const counters = 'eval("`"+(this.paperNumberFormat||this.defaultPaperNumberFormat).replace("paperNo",t).replace("paperCount",e)+"`")'
  if (!bundle.includes(counters)) throw new Error(t('printing.loadFailed'))
  const entry = doc.createElement('script')
  entry.nonce = nonce
  entry.textContent = bundle.replace(counters, () =>
    '(this.paperNumberFormat||this.defaultPaperNumberFormat).replaceAll("${paperNo}",t).replaceAll("${paperCount}",e)')
  doc.head.append(entry)
  entry.remove()
  const plugin = win['vue-plugin-hiprint']
  plugin.disAutoConnect()
  const hip = plugin.hiprint
  const style = doc.createElement('style')
  style.textContent = colorStyles + printStyles + styles
  doc.head.append(style)
  doc.addEventListener('click', event => {
    if ((event.target as Element).closest('a')) event.preventDefault()
  }, true)
  // Arrays passed into the iframe must belong to hiprint's realm.
  const local = <T>(value:T):T => win.JSON.parse(JSON.stringify(value))
  function configure(box?: Toolbox) {
    const providers = box ? [{ addElementTypes(manager: Manager) {
      manager.removePrintElementTypes('luxiu')
      manager.addPrintElementTypes('luxiu', [new hip.PrintElementTypeGroup('luxiu', local(box.tools))])
    }}] : []
    hip.init({ providers, lang:isEnglish(localeState.code) ? 'en' : 'cn', showAdsorbLine:true })
  }
  return {
    design(layout: Layout, box: Toolbox, changed: () => void) {
      configure(box)
      const instance = new hip.PrintTemplate({ template:local(layout), settingContainer:'#settings',
        paginationContainer:'#panels', dataMode:1, onDataChanged:changed, fields:local(box.fields) })
      instance.design('#paper', { grid:true })
      return instance
    },
    bindTools(box: Toolbox, template: Template) {
      configure(box)
      template.setFields(local(box.fields))
      hip.PrintElementTypeManager.buildByHtml(win.jQuery('#tools [tid]'))
    },
    preview(layout: Layout, data: object) {
      configure()
      const template = new hip.PrintTemplate({ template:local(layout) })
      doc.getElementById('paper')!.replaceChildren(template.getHtml(local(data))[0])
      const { width, height } = layout.panels[0]
      style.textContent += '@page { margin:0; size:' + width + 'mm ' + height + 'mm }'
    },
    local,
  }
}
