import { Image as TImage, ImageViewer as TImageViewer } from 'tdesign-vue-next'
/** 测试 --> 浏览器只接受受控图片、纯文本和 PDF 预览类型。 */
import { expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { compileStyle, parse } from 'vue/compiler-sfc'
import previewSource from '../src/modules/file/components/FilePreviewDialog.vue?raw'
import FilePreviewDialog from '../src/modules/file/components/FilePreviewDialog.vue'
import { canPreviewFile, previewType } from '../src/modules/file/api/filePreview'

it('uses the teleported image viewer and revokes only live preview URLs on replace and close', async () => {
  const create = vi.fn().mockReturnValueOnce('blob:first').mockReturnValueOnce('blob:second')
  const revoke = vi.fn()
  vi.stubGlobal('URL', class extends URL { static createObjectURL = create; static revokeObjectURL = revoke })
  const load = async () => new Blob([], {type:'image/png'})
  const view = mount(FilePreviewDialog,{props:{name:'a.png',modelValue:true,load},
    global:{stubs:{PageDialog:{template:'<div><slot/></div>'}}}})
  try {
    await flushPromises()
    expect(view.getComponent(TImage).props()).toMatchObject({
      src:'blob:first', alt:'a.png', fit:'contain',
    })
    expect(view.getComponent(TImageViewer).props('images')).toEqual(['blob:first'])
    await view.setProps({name:'b.png'})
    await flushPromises()
    expect(view.getComponent(TImageViewer).props('images')).toEqual(['blob:second'])
    await view.setProps({modelValue:false})
    expect(view.findComponent(TImage).exists()).toBe(false)
  } finally {
    view.unmount()
    vi.unstubAllGlobals()
  }
  expect(revoke.mock.calls).toEqual([['blob:first'],['blob:second']])
})

it('排除 SVG、HTML 和无媒体类型的响应', () => {
  expect(previewType(new Blob([], { type: 'image/png' }))).toBe('image')
  expect(previewType(new Blob([], { type: 'application/pdf' }))).toBe('pdf')
  for (const type of ['image/svg+xml', 'text/html', 'application/octet-stream', '']) {
    expect(() => previewType(new Blob([], { type }))).toThrow('安全预览')
  }
})

it('空白名单禁用预览，文件权限、白名单和实际响应必须分别通过', () => {
  const file = { mediaType: 'image/png', canPreview: true }
  const png = new Blob([], { type: 'image/png; charset=utf-8' })
  const allowed = ['IMAGE/PNG', 'image/svg+xml']
  expect(canPreviewFile(file)).toBe(true)
  expect(canPreviewFile(file, [])).toBe(false)
  expect(() => previewType(png, [])).toThrow()
  expect(canPreviewFile(file, allowed)).toBe(true)
  expect(previewType(png, allowed)).toBe('image')
  expect(canPreviewFile({ ...file, canPreview: false }, allowed)).toBe(false)
  expect(canPreviewFile({ ...file, mediaType: 'image/svg+xml' }, allowed)).toBe(false)
  for (const type of ['image/jpeg', 'application/pdf', 'image/svg+xml']) {
    expect(() => previewType(new Blob([], { type }), allowed)).toThrow()
  }
})

it('renders UTF-8 as literal text and offers the file download if the media type is unsupported',async()=>{
  const content = '<strong>original</strong>'
  const load = vi.fn().mockResolvedValueOnce({type:'text/plain; charset=UTF-8',arrayBuffer:async()=>new TextEncoder().encode(content).buffer})
    .mockResolvedValueOnce(new Blob([],{type:'text/html'}))
  const download = vi.fn()
  const view = mount(FilePreviewDialog,{props:{name:'a.txt',modelValue:true,load,download},
    global:{stubs:{PageDialog:{template:'<div><slot/><slot name="footer"/></div>'}}}})
  await flushPromises()
  expect(view.get('pre').text()).toBe(content)
  expect(view.find('strong').exists()).toBe(false)
  await view.setProps({name:'other.html'})
  await flushPromises()
  expect(view.find('pre').exists()).toBe(false)
  expect(view.find('iframe').exists()).toBe(false)
  await view.get('button').trigger('click')
  expect(download).toHaveBeenCalledOnce()
  view.unmount()
})

it('预览内容独立滚动，错误和加载状态恢复弹窗正文滚动', async () => {
  const load = vi.fn().mockResolvedValueOnce({
    type: 'text/plain', arrayBuffer: async () => new TextEncoder().encode('示例\n'.repeat(400)).buffer,
  }).mockResolvedValueOnce(new Blob([], { type: 'text/html' }))
  const css = document.createElement('style')
  const scope = (FilePreviewDialog as { __scopeId?: string }).__scopeId
  const source = parse(previewSource).descriptor.styles[0].content
  css.textContent = '.page-dialog > .t-dialog__body { overflow:auto }\n' +
    compileStyle({ source, filename: 'FilePreviewDialog.vue', id: scope ?? 'preview', scoped: true }).code
  document.head.append(css)
  const view = mount(FilePreviewDialog, { props: { modelValue: true, name: 'a.txt', load } })
  try {
    await flushPromises()
    const body = document.querySelector<HTMLElement>('.t-dialog.page-dialog.file-preview-dialog > .t-dialog__body')!
    expect(getComputedStyle(body).overflow).toBe('hidden')
    expect(getComputedStyle(body.querySelector('pre')!).overflow).toBe('auto')
    expect(getComputedStyle(body.querySelector('pre')!).marginTop).toBe('0px')
    await view.setProps({ name: 'other.html' })
    await flushPromises()
    expect(body.querySelector('.t-alert')).not.toBeNull()
    expect(getComputedStyle(body).overflow).toBe('auto')
  } finally {
    view.unmount()
    css.remove()
  }
})
