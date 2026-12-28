<script setup lang="ts">
import { computed, watch } from 'vue'
import { ElButton, ElMessageBox } from 'element-plus'
import { EditorContent, useEditor, type Editor } from '@tiptap/vue-3'
import StarterKit from '@tiptap/starter-kit'
import Underline from '@tiptap/extension-underline'
import Link from '@tiptap/extension-link'
import TextAlign from '@tiptap/extension-text-align'
import Placeholder from '@tiptap/extension-placeholder'
import { TableKit } from '@tiptap/extension-table'
import OfflineIcon from '../modules/menu/OfflineIcon.vue'
import { t } from '../modules/localization/messages'
import { sanitizeHtml, validLink } from '../utils/sanitizeHtml'

const props = defineProps<{ disabled?: boolean }>()
const content = defineModel<string>({ required: true })
let lastOutput: string | undefined
const editor = useEditor({
  editable: !props.disabled,
  content: sanitizeHtml(content.value),
  extensions: [
    StarterKit.configure({ heading: { levels: [1, 2, 3, 4] }, link: false, underline: false, trailingNode: false }),
    Underline, TableKit,
    Link.configure({
      openOnClick: false, autolink: false, linkOnPaste: false, isAllowedUri: validLink,
      HTMLAttributes: { target: '_blank', rel: 'noopener noreferrer' },
    }),
    TextAlign.configure({ types: ['heading', 'paragraph'], alignments: ['left', 'center', 'right'] }),
    Placeholder.configure({ placeholder: () => t('notice.bodyRequired') }),
  ],
  editorProps: {
    attributes: () => ({
      class: 'editor-content', role: 'textbox', 'aria-multiline': 'true', 'aria-required': 'true',
      'aria-label': t('notice.body'), 'aria-readonly': String(!!props.disabled),
    }),
    transformPastedHTML: sanitizeHtml,
    handleDOMEvents: { drop: (_, event) => { event.preventDefault(); return true } },
    handleKeyDown: (_, event) => {
      if (props.disabled || event.isComposing || !(event.ctrlKey || event.metaKey) || event.key.toLowerCase() !== 'k') return false
      if (editor.value) void addLink(editor.value)
      return true
    },
  },
  onUpdate: ({ editor }) => {
    if (props.disabled) return
    lastOutput = editor.isEmpty ? '' : sanitizeHtml(editor.getHTML())
    content.value = lastOutput
  },
})

watch(() => props.disabled, disabled => editor.value?.setEditable(!disabled, false))
watch(content, value => {
  const current = editor.value
  // Never replace the document for an echoed v-model update. It would reset the selection during IME input.
  if (current && value !== lastOutput) {
    current.commands.setContent(sanitizeHtml(value), { emitUpdate: false })
  }
  lastOutput = undefined
})

async function addLink(current: Editor) {
  const previous = current.getAttributes('link').href
  const selection = current.state.selection
  try {
    const result = await ElMessageBox.prompt(t('notice.enterUrl'), t('notice.addLink'), {
      inputValue: previous, inputValidator: input => validLink(input?.trim() ?? '') || t('notice.urlHint'),
    })
    const href = result.value.trim()
    if (current.isDestroyed || props.disabled || !validLink(href) || selection.$from.doc !== current.state.doc) return
    const chain = current.chain().focus().setTextSelection({ from: selection.from, to: selection.to })
    if (selection.empty && !previous) {
      chain.insertContent({ type: 'text', text: href, marks: [{ type: 'link', attrs: { href } }] }).run()
    } else {
      chain.extendMarkRange('link').setLink({ href }).run()
    }
  } catch { /* prompt dismissed */ }
}

const tools = computed(() => {
  const e = editor.value
  if (!e) return []
  const chain = () => e.chain().focus()
  return [
    { id: 'bold', icon: 'bold', run: () => chain().toggleBold().run() },
    { id: 'italic', icon: 'italic', run: () => chain().toggleItalic().run() },
    { id: 'underline', icon: 'underline', run: () => chain().toggleUnderline().run() },
    { id: 'strike', icon: 'strikethrough', run: () => chain().toggleStrike().run() },
    ...([2, 3] as const).map(level => ({
      id: 'h' + level, label: t('notice.headingLevel', { level }), icon: 'h-' + level,
      active: e.isActive('heading', { level }), run: () => chain().toggleHeading({ level }).run(),
    })),
    { id: 'bullets', icon: 'list-unordered', active: e.isActive('bulletList'), run: () => chain().toggleBulletList().run() },
    { id: 'ordered', icon: 'list-ordered', active: e.isActive('orderedList'), run: () => chain().toggleOrderedList().run() },
    { id: 'quote', icon: 'double-quotes-l', active: e.isActive('blockquote'), run: () => chain().toggleBlockquote().run() },
    { id: 'preformatted', icon: 'code-block', active: e.isActive('codeBlock'), run: () => chain().toggleCodeBlock().run() },
    { id: 'addLink', icon: 'link', active: e.isActive('link'), run: () => addLink(e) },
    ...(['left', 'center', 'right'] as const).map(textAlign => ({
      id: 'align' + textAlign[0].toUpperCase() + textAlign.slice(1), icon: 'align-' + textAlign,
      active: e.isActive({ textAlign }), run: () => chain().setTextAlign(textAlign).run(),
    })),
    { id: 'undo', icon: 'arrow-go-back-line', disabled: !e.can().undo(), run: () => chain().undo().run() },
    { id: 'redo', icon: 'arrow-go-forward-line', disabled: !e.can().redo(), run: () => chain().redo().run() },
    { id: 'removeFormat', icon: 'format-clear', run: () => chain().unsetAllMarks().clearNodes().unsetTextAlign().run() },
  ].map(tool => ({
    ...tool, label: 'label' in tool ? tool.label : t('notice.' + tool.id),
    disabled: props.disabled || ('disabled' in tool && tool.disabled),
    active: 'active' in tool ? tool.active : e.isActive(tool.id),
  }))
})
</script>

<template>
  <div class="full-line copy-editor" :class="{ 'is-disabled': disabled }">
    <div class="editor-toolbar" role="group" :aria-label="t('notice.format')">
      <el-button v-for="tool in tools" :key="tool.id" text
        :data-command="tool.id" :disabled="tool.disabled" :aria-pressed="tool.active"
        @mousedown.prevent @click="tool.run()">
        <OfflineIcon :name="'ri:' + tool.icon" aria-hidden="true" />{{ tool.label }}
      </el-button>
    </div>
    <EditorContent :editor="editor" />
  </div>
</template>

<style scoped>
.copy-editor { min-width: 0; }
.copy-editor:focus-within { border-color: var(--accent); }
.copy-editor .editor-toolbar { gap: 4px; padding: 8px; }
.editor-toolbar .el-button { margin: 0; min-height: calc(30px + 2 * var(--density-step)); padding: 4px 6px; color: var(--text); }
.editor-toolbar .el-button[aria-pressed=true] { background: var(--tint); color: var(--accent); }
.editor-toolbar .el-button.is-disabled { color: var(--el-text-color-disabled); }
.editor-toolbar :deep(.el-button > span) { gap: 4px; }
.editor-toolbar :deep(svg) { width: 16px; height: 16px; }
.copy-editor :deep(.editor-content) { border-radius: 0; max-height: 48dvh; overflow-y: auto; }
.copy-editor :deep(.editor-content pre) { white-space: pre-wrap; }
.copy-editor :deep(.editor-content a) { color: var(--accent); text-decoration: underline; }
.copy-editor :deep(.is-editor-empty:first-child::before) {
  content: attr(data-placeholder); color: var(--muted); float: left; height: 0; pointer-events: none;
}
.is-disabled :deep(.editor-content) { background: var(--sub); color: var(--muted); }
</style>
