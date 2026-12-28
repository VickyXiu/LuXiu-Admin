/** 测试 --> 浏览器只接受受控图片、纯文本和 PDF 预览类型。 */
import { expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { ElImage } from 'element-plus'
import FilePreviewDialog from '../src/modules/file/components/FilePreviewDialog.vue'
import { canPreviewFile, previewType } from '../src/modules/file/filePreview'

it('uses the teleported image viewer and revokes only live preview URLs on replace and close', async () => {
  const create = vi.fn().mockReturnValueOnce('blob:first').mockReturnValueOnce('blob:second')
  const revoke = vi.fn()
  vi.stubGlobal('URL', class extends URL { static createObjectURL = create; static revokeObjectURL = revoke })
  const load = async () => new Blob([], {type:'image/png'})
  const view = mount(FilePreviewDialog,{props:{name:'a.png',modelValue:true,load},
    global:{stubs:{PageDialog:{template:'<div><slot/></div>'}}}})
  try {
    await flushPromises()
    expect(view.getComponent(ElImage).props()).toMatchObject({
      src:'blob:first', previewSrcList:['blob:first'], previewTeleported:true, fit:'contain',
    })
    await view.setProps({name:'b.png'})
    await flushPromises()
    expect(view.getComponent(ElImage).props('previewSrcList')).toEqual(['blob:second'])
    await view.setProps({modelValue:false})
    expect(view.findComponent(ElImage).exists()).toBe(false)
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
