namespace LuXiu.Core;

public sealed partial class DevelopmentTools
{
    private sealed record PageField(string Prop, string Label, string ControlType, string QueryType, bool InList,
        bool InForm, bool Reference);

    // 预览、目录生成和 ZIP 共享同一个页面模板，树和主子表在生成时选择所需的片段。
    private static CodeFile VuePage(CodegenInput input, PageField[] fields, string? treeKey = null,
        string? treeParent = null, PageField[]? details = null)
    {
        var tree = treeKey != null;
        var sub = details != null;
        var table = tree ? "t-enhanced-table" : "t-table";
        var tableImport = tree ? "EnhancedTable as TEnhancedTable" : "Table as TTable";
        var treeConfig = tree ? " :tree=\"{ treeNodeColumnIndex: 0 }\"" : "";
        var list = tree ? $$$"""
            type TreeNode = { value: Row; label: string; children: TreeNode[] }
            const keyField = '{{{treeKey}}}'
            const parentField = '{{{treeParent}}}'
            function treeRows(nodes: TreeNode[]): TableRowData[] {
              return nodes.map(node => ({ key: node.value[keyField], value: node.value,
                children: node.children.length ? treeRows(node.children) : undefined }))
            }
            function treeChoices(nodes: TreeNode[]): Choice[] {
              return nodes.map(node => ({ value: node.value[keyField], label: node.label,
                children: node.children.length ? treeChoices(node.children) : undefined }))
            }
            const records = computed(() => treeRows(props.rows))
            const parents = computed(() => treeChoices(props.rows))
            """ : """
            const records = computed(() => props.rows.map((value, index) => ({ key: value.id ?? index, value })))
            """;
        var childScript = sub ? $$$"""
            const detailFields: Field[] = {{{JsonSerializer.Serialize(details, JsonSerializerOptions.Web)}}}
            const detailColumns = computed(() => columnsFor(detailFields, 'editor'))
            let sequence = 0
            const detailRows = ref<{ key: number; value: Row }[]>([])
            function detailRow(value: Row) {
              return { key: ++sequence, value: { ...value } }
            }
            """ : "";
        var childTable = sub ? """
                    <div class="flex min-w-0 flex-col gap-2">
                      <t-button class="self-end gap-1" theme="default" variant="outline" @click="detailRows.push(detailRow({}))">
                        <template #icon><AddIcon /></template>{{ t('common.add') }}
                      </t-button>
                      <div class="overflow-x-auto">
                        <t-table row-key="key" :data="detailRows" :columns="detailColumns">
                          <template #editor="{ row, colIndex }">
                            <FieldEditor :field="detailFields[colIndex]" :row="row.value" />
                          </template>
                          <template #actions="{ rowIndex }">
                            <t-button class="gap-1" theme="danger" variant="text" @click="detailRows.splice(rowIndex, 1)">
                              <template #icon><DeleteIcon /></template>{{ t('common.remove') }}
                            </t-button>
                          </template>
                        </t-table>
                      </div>
                    </div>
            """ : "";
        var config = fields.Select(f => f.Prop == treeParent ? f with { ControlType = "TreeSelector" } : f);
        var vue = $$$"""
            <script setup lang="ts">
            import { computed, defineAsyncComponent, ref, watch } from 'vue'
            import { createReusableTemplate } from '@vueuse/core'
            import {
              Button as TButton, Dialog as TDialog, Form as TForm, FormItem as TFormItem, {{{tableImport}}},
              DatePicker as TDatePicker, Input as TInput, InputNumber as TInputNumber, Select as TSelect,
              Switch as TSwitch, Textarea as TTextarea, TreeSelect as TTreeSelect, Upload as TUpload, type TableRowData
            } from 'tdesign-vue-next'
            import { AddIcon, CheckIcon, CloseIcon, EditIcon{{{(sub ? ", DeleteIcon" : "")}}} } from 'tdesign-icons-vue-next'
            import ListPagination from '../../components/ListPagination.vue'
            import { t } from '../localization/locale'

            type Row = TableRowData
            type Choice = { value: string | number; label: string; children?: Choice[] }
            type Field = { prop: string; label: string; controlType: string; queryType: string; inList: boolean; inForm: boolean; reference: boolean }
            type Command = { value: Row{{{(sub ? "; details: Row[]" : "")}}} }
            const props = defineProps<{
              rows: {{{(tree ? "TreeNode" : "Row")}}}[]
              command?: Command
              options?: Record<string, Choice[]>
              labels?: Record<string, string>
              pagination?: { total: number; page: number; size: number }
            }>()
            const emit = defineEmits<{ save: [command: Command]; {{{(sub ? "edit: [row: Row]; " : "")}}}page: [page: number]; size: [size: number] }>()
            const TiptapEditor = defineAsyncComponent(() => import('../../components/TiptapEditor.vue'))
            const [DefineEditor, FieldEditor] = createReusableTemplate<{ field: Field; row: Row }>()
            const fields: Field[] = {{{JsonSerializer.Serialize(config, JsonSerializerOptions.Web)}}}
            const listFields = fields.filter(field => field.inList)
            const formFields = fields.filter(field => field.inForm)
            const columns = computed(() => columnsFor(listFields, 'display'))
            const visible = ref(false)
            const draft = ref<Row>({})
            {{{list}}}
            {{{childScript}}}

            function label(field: Field) {
              return props.labels?.[field.prop] ?? field.label
            }

            function columnsFor(items: Field[], cell: string) {
              return [
                ...items.map(field => ({ colKey: field.prop, title: label(field), cell, minWidth: 160 })),
                { colKey: '$actions', title: t('common.actions'), cell: 'actions', width: 120 }
              ]
            }

            function choices(field: Field) {
            {{{(tree ? "  if (field.prop === parentField) return parents.value" : "")}}}
              return props.options?.[field.prop] ?? []
            }

            function selected(items: Choice[], value: unknown): Choice | undefined {
              for (const item of items) {
                if (item.value === value) return item
                const child = item.children && selected(item.children, value)
                if (child) return child
              }
            }

            function display(field: Field, row: Row) {
              const value = row[field.prop]
              if (field.reference || props.options?.[field.prop] || field.controlType === 'DictSelector' || field.controlType === 'TreeSelector')
                return selected(choices(field), value)?.label ?? '—'
              return value ?? '—'
            }

            function open(command: Command) {
              draft.value = { ...command.value }
            {{{(sub ? "  detailRows.value = command.details.map(detailRow)" : "")}}}
              visible.value = true
            }
            watch(() => props.command, command => {
              if (command) open(command)
              else visible.value = false
            }, { immediate: true })

            function save() {
              emit('save', { value: { ...draft.value }{{{(sub ? ", details: detailRows.value.map(row => ({ ...row.value }))" : "")}}} })
            }
            </script>

            <template>
              <DefineEditor v-slot="{ field, row }">
                <t-tree-select v-if="field.controlType === 'TreeSelector'" :data="choices(field)" clearable filterable
                  :tree-props="{ checkStrictly: true }" :model-value="selected(choices(field), row[field.prop])?.value"
                  @update:model-value="row[field.prop] = $event" />
                <t-select v-else-if="field.reference || options?.[field.prop] || field.controlType === 'DictSelector'" :options="choices(field)" clearable filterable
                  :model-value="selected(choices(field), row[field.prop])?.value" @update:model-value="row[field.prop] = $event" />
                <t-input-number v-else-if="field.controlType === 'InputNumber'" v-model="row[field.prop]" />
                <t-date-picker v-else-if="field.controlType === 'DatePicker'" v-model="row[field.prop]" clearable />
                <t-textarea v-else-if="field.controlType === 'TextArea'" v-model="row[field.prop]" />
                <t-switch v-else-if="field.controlType === 'Switch'" v-model="row[field.prop]" />
                <t-upload v-else-if="field.controlType === 'Upload'" v-model="row[field.prop]" :auto-upload="false" />
                <TiptapEditor v-else-if="field.controlType === 'Editor'" v-model="row[field.prop]" />
                <t-input v-else v-model="row[field.prop]" clearable />
              </DefineEditor>
              <section class="flex h-full min-h-0 min-w-0 flex-col gap-3">
                <div class="heading-actions flex flex-wrap justify-end gap-2">
                  <t-button class="gap-1" theme="primary" @click="open({ value: {}{{{(sub ? ", details: []" : "")}}} })">
                    <template #icon><AddIcon /></template>{{ t('common.add') }}
                  </t-button>
                </div>
                <div class="min-h-0 min-w-0 flex-1 overflow-auto">
                  <{{{table}}} row-key="key" :data="records" :columns="columns"{{{treeConfig}}}>
                    <template #display="{ row, colIndex }">{{ display(listFields[colIndex], row.value) }}</template>
                    <template #actions="{ row }">
                      <t-button class="gap-1" theme="primary" variant="text" @click="{{{(sub ? "emit('edit', row.value)" : "open({ value: row.value })")}}}">
                        <template #icon><EditIcon /></template>{{ t('common.edit') }}
                      </t-button>
                    </template>
                  </{{{table}}}>
                </div>
                <ListPagination v-if="pagination" v-bind="pagination" @change="emit('page', $event)" @size="emit('size', $event)" />
                <t-dialog v-model:visible="visible" :header="t(draft.id ? 'common.edit' : 'common.add')"
                  width="min(56rem, calc(100vw - 2rem))" :close-on-overlay-click="false">
                  <div class="flex max-h-[65vh] min-w-0 flex-col gap-4 overflow-auto">
                    <t-form :data="draft" label-align="top" class="grid gap-4 sm:grid-cols-2" @submit="save">
                      <t-form-item v-for="field in formFields" :key="field.prop" :name="field.prop" :label="label(field)">
                        <FieldEditor :field="field" :row="draft" />
                      </t-form-item>
                    </t-form>
            {{{childTable}}}
                  </div>
                  <template #footer>
                    <div class="flex flex-wrap justify-end gap-2">
                      <t-button class="gap-1" theme="default" variant="outline" @click="visible = false">
                        <template #icon><CloseIcon /></template>{{ t('common.cancel') }}
                      </t-button>
                      <t-button class="gap-1" theme="primary" @click="save">
                        <template #icon><CheckIcon /></template>{{ t('common.save') }}
                      </t-button>
                    </div>
                  </template>
                </t-dialog>
              </section>
            </template>
            """;
        return new($"web/src/modules/{input.ModuleName}/{input.EntityName}Page.vue", "vue", vue);
    }
}
