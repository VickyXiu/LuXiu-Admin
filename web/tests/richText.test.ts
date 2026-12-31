import { nextTick } from 'vue'
import { afterEach, expect, it, vi } from 'vitest'
import { enableAutoUnmount, mount } from '@vue/test-utils'
import { htmlToText, isRichText, sanitizeHtml, textToHtml, validLink } from '../src/utils/sanitizeHtml'
import NoticeContent from '../src/modules/collaboration/components/NoticeContent.vue'
import RichTextEditor from '../src/components/RichTextEditor.vue'
import { EditorContent } from '@tiptap/vue-3'
import { createPinia, setActivePinia } from 'pinia'
import { useSessionStore } from '../src/modules/tenancy/composables/sessionStore'
import { Button as TButton } from 'tdesign-vue-next'
import SysDict from '../src/components/SysDict.vue'

it('rebuilds allowed notice formatting, removing foreign subtrees and all supplied styling and handlers', () => {
  const input = '<div class="note"><b style="color:red" onclick="ignored()">Memo</b><strike>old</strike>' +
    '<img alt="unused"><svg><text>extra</text></svg><script>ignored()</script><iframe></iframe></div>'
  expect(sanitizeHtml(input)).toBe('<p><b>Memo</b><s>old</s></p>')
  const rich = '<h2>Heading</h2><ol><li>One</li></ol><blockquote><pre><code>sample</code></pre></blockquote>'
  expect(sanitizeHtml(rich)).toEqual(rich)
  expect(sanitizeHtml(sanitizeHtml(input))).toEqual(sanitizeHtml(input))
})

it('keeps alignment only on paragraphs and h1–h4 and drops non-notice subtrees', () => {
  const removed = ['button','textarea','select','template','audio','video','math','svg','object']
  for (const tag of removed) expect(sanitizeHtml(`<${tag}>hidden</${tag}>`)).toBe('')
  for (const tag of ['p','h1','h2','h3','h4','div','span','strong','li','a']) {
    const result = sanitizeHtml(`<${tag} style="text-align: center; color:red" href="https://example.test" data-x="a" aria-label="b">text</${tag}>`)
    expect(result.includes('style="text-align: center;"')).toBe(['p','h1','h2','h3','h4','div'].includes(tag))
    expect(result.includes('href=')).toBe(tag === 'a')
    expect(result).not.toMatch(/data-x|aria-label|color:/)
  }
})

it('accepts only explicit web and mail links and controls how links open', () => {
  for (const href of ['mailto:editor@example.test', 'http://example.test', 'https://example.test/path']) {
    expect(validLink(href)).toBe(true)
    expect(sanitizeHtml('<a href="' + href + '" target="_self">Docs</a>'))
      .toBe('<a href="' + href + '" target="_blank" rel="noopener noreferrer">Docs</a>')
  }
  for (const href of ['data:,text', 'javascript:void(0)', '//example.test', 'file:///sample', '', 'mailto:']) {
    expect(sanitizeHtml('<a href="' + href + '">Docs</a>')).toBe('Docs')
  }
})

it('recognizes only HTML as rich content and keeps plain text literal on read and conversion', () => {
  const content = '<h2>First</h2><p>Second<br>line</p>'
  for (const format of ['PLAIN', 'HTML', 'unknown']) {
    const view = mount(NoticeContent, { props: { format, content } })
    const rich = format === 'HTML'
    expect(isRichText(format)).toBe(rich)
    expect(view.find('h2').exists()).toBe(rich)
    if (!rich) expect(view.text()).toBe(content)
    view.unmount()
  }
  expect(htmlToText(content)).toBe('First\nSecond\nline')
  expect(htmlToText(textToHtml('<team>\n&\n'))).toBe('<team>\n&\n')
})

enableAutoUnmount(afterEach)

async function openEditor(modelValue = '') {
  setActivePinia(createPinia())
  useSessionStore().dicts = { notice_content_format: [{ value: 'HTML', label: 'Rich' }, { value: 'PLAIN', label: 'Plain' }] }
  const view = mount(RichTextEditor, { attachTo: document.body, global:{stubs:{teleport:true}}, props: { modelValue, format: 'HTML' } })
  await vi.dynamicImportSettled()
  await nextTick()
  const editor = view.getComponent(EditorContent).props('editor')!
  const click = (name: string) => view.get('[data-command=' + name + ']').trigger('click')
  const output = () => view.emitted('update:modelValue')?.at(-1)?.[0]
  return { view, editor, click, output }
}

it('hydrates safe HTML, edits via TipTap and switches formats without interpreting plain text', async () => {
  const { view, editor, output, click } = await openEditor('<h3 id="ignored">First</h3>')
  expect(view.get('.editor-content').element.innerHTML).toBe('<h3>First</h3>')
  expect(output()).toBeUndefined()
  editor.commands.selectAll()
  editor.commands.insertContent('Second')
  await nextTick()
  expect(output()).toContain('Second')
  editor.commands.selectAll()
  await click('bold')
  expect(output()).toContain('<strong>Second</strong>')
  await click('alignCenter')
  expect(output()).toContain('text-align: center')
  await view.setProps({ modelValue: output() as string })
  expect(editor.commands.undo()).toBe(true)
  expect(output()).not.toContain('text-align')
  expect(editor.commands.redo()).toBe(true)
  expect(output()).toContain('text-align: center')
  view.getComponent(SysDict).vm.$emit('change', 'PLAIN')
  expect(view.emitted('update:format')?.[0]).toEqual(['PLAIN'])
  expect(output()).toBe('Second')
  await view.setProps({ format: 'PLAIN', modelValue: 'Second' })
  expect(editor.isDestroyed).toBe(true)
  expect(view.find('.editor-toolbar').exists()).toBe(false)
  await view.get('textarea').setValue('<team>')
  expect(output()).toBe('<team>')
  await view.setProps({ modelValue: '<team>' })
  view.getComponent(SysDict).vm.$emit('change', 'HTML')
  expect(output()).toBe('&lt;team&gt;')
})

it('clears enclosing lists and blocks when the whole document is selected', async () => {
  const { editor, click, output } = await openEditor('<blockquote><ol><li><b>One</b></li><li>Two</li></ol></blockquote>')
  editor.commands.selectAll()
  await click('removeFormat')
  expect(output()).toBe('<p>One</p><p>Two</p>')
})

it('updates externally supplied content, preserves tables and locks all controls when disabled', async () => {
  const { view, editor, output } = await openEditor()
  expect(view.get('.editor-content p').attributes('data-placeholder')).toBe('请输入公告正文')
  await view.setProps({ disabled: true, modelValue: '<table><tr><td>Cell</td></tr></table><script>bad()</script>' })
  expect(view.get('.editor-content td').text()).toBe('Cell')
  expect(editor.isEditable).toBe(false)
  expect(editor.getText()).not.toContain('bad')
  expect(view.findAll('.editor-toolbar button').every(item => item.attributes('disabled') != null)).toBe(true)
  view.getComponent(SysDict).vm.$emit('change', 'PLAIN')
  expect(view.emitted('update:format')).toBeUndefined()
  expect(output()).toBeUndefined()
  await view.setProps({ disabled: false })
  expect(editor.isEditable).toBe(true)
})

it('filters pasted markup and retains only approved paragraph and heading alignment', async () => {
  const { view, editor, click, output } = await openEditor('More')
  const html = '<p style="text-align: right; color: red" onclick="bad()">Safe</p><a href="javascript:x">text</a>'
  expect(editor.view.props.transformPastedHTML?.(html, editor.view)).toBe('<p style="text-align: right;">Safe</p>text')
  expect(sanitizeHtml('<h3 style="text-align: justify">x</h3>')).toBe('<h3>x</h3>')
  editor.commands.selectAll()
  await click('addLink')
  const input = view.get('input[type=url]')
  const confirm = view.findAllComponents(TButton).find(btn => btn.props('theme') === 'primary')!
  await input.setValue('javascript:bad()')
  await confirm.trigger('click')
  expect(view.get('[role=alert]').text()).toBeTruthy()
  await input.setValue('https://example.test')
  await confirm.trigger('click')
  expect(output()).toContain('<a href="https://example.test" target="_blank" rel="noopener noreferrer">More</a>')
})
