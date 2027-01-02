<script setup lang="ts">
import { Button as TButton, Checkbox as TCheckbox, Input as TInput, InputNumber as TInputNumber, Slider as TSlider } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { computed } from 'vue'
import { editorRowKey } from '../../../utils/editorRowKey'
import { DeleteIcon as Delete, ViewModuleIcon as Grid, AddIcon as Plus } from 'tdesign-icons-vue-next'
import { formColumns, validSpan } from '../../../components/formGrid'
import { t } from '../../configuration/composables/localeStore'
import { useFieldKinds } from '../composables/useFieldKinds'
import { changeKind, type BuilderField } from '../model/formSchema'

const kinds = useFieldKinds()
const field = defineModel<BuilderField>({ required: true })
const span = computed(() => field.value.span ?? formColumns)
const presets = [[4,'1/6'],[6,'1/4'],[8,'1/3'],[12,'1/2'],[16,'2/3'],[18,'3/4'],[24,'']] as const
function setSpan(value: unknown) {
  if (value == null) delete field.value.span
  else if (validSpan(value)) field.value.span = value
}
function limit(key: 'min' | 'max', value?: number | null) {
  if (value == null) delete field.value[key]
  else field.value[key] = value
}
</script>

<template>
  <div class="form-grid properties gap-3">
    <label>{{ t('devtools.formBuilder.label') }}
      <t-input v-native-field v-model="field.label" :aria-label="t('devtools.formBuilder.label')" />
    </label>
    <label>{{ t('devtools.formBuilder.key') }}
      <t-input v-native-field v-model="field.key" :aria-label="t('devtools.formBuilder.key')" />
    </label>
    <label>{{ t('devtools.formBuilder.kind') }}
      <AdaptiveSelect :model-value="field.kind" :options="kinds" :aria-label="t('devtools.formBuilder.kind')" @change="value => changeKind(field, value)" />
    </label>
    <section class="span-panel" :aria-label="t('devtools.formBuilder.span')">
      <div class="span-heading">
        <strong>{{ t('devtools.formBuilder.span') }}</strong>
        <output>{{ Math.round(span / formColumns * 1000) / 10 }}%</output>
      </div>
      <div class="span-controls">
        <t-slider :model-value="span" :min="1" :max="formColumns" :step="1" :aria-label="t('devtools.formBuilder.span')"
          @update:model-value="setSpan" />
        <t-input-number v-native-field :model-value="span" :min="1" :max="formColumns" :step="1" :decimal-places="0"
          theme="column" :aria-label="t('devtools.formBuilder.span')" @update:model-value="setSpan" />
      </div>
      <div class="span-ruler" aria-hidden="true">
        <span v-for="n in formColumns" :key="n" :class="{ filled:n <= span }" />
      </div>
      <div class="span-heading">
        <span>{{ t('devtools.formBuilder.spanPresets') }}</span>
        <span>{{ span }} / {{ formColumns }}</span>
      </div>
      <div class="span-presets">
        <t-button :theme="span === count ? 'primary' : 'default'" v-for="[count, ratio] in presets" :key="count" :aria-pressed="span === count" :variant="span === count ? 'base' : 'outline'" @click="setSpan(count)"><template #icon><Grid /></template>
          <span>{{ t('devtools.formBuilder.spanColumns', { count }) }}</span>
          <small>{{ ratio || t('devtools.formBuilder.fullRow') }}</small>
        </t-button>
      </div>
    </section>
    <div class="flags">
      <t-checkbox v-model="field.required">{{ t('form.requiredLabel') }}</t-checkbox>
      <t-checkbox v-if="field.kind === 'select' || field.kind === 'user'" v-model="field.multiple">{{ t('devtools.formBuilder.multiple') }}</t-checkbox>
    </div>
    <label v-if="field.kind !== 'switch'">{{ t('devtools.formBuilder.placeholder') }}
      <t-input v-native-field v-model="field.placeholder" :aria-label="t('devtools.formBuilder.placeholder')" />
    </label>
    <label>{{ t('devtools.formBuilder.help') }}
      <t-input v-native-field v-model="field.help" :aria-label="t('devtools.formBuilder.help')" />
    </label>
    <div v-if="field.kind === 'integer'" class="limits">
      <label>{{ t('devtools.formBuilder.min') }}
        <t-input-number v-native-field :model-value="field.min" @update:model-value="limit('min', $event)"
          :aria-label="t('devtools.formBuilder.min')" theme="normal" :decimal-places="0" />
      </label>
      <label>{{ t('devtools.formBuilder.max') }}
        <t-input-number v-native-field :model-value="field.max" @update:model-value="limit('max', $event)"
          :aria-label="t('devtools.formBuilder.max')" theme="normal" :decimal-places="0" />
      </label>
    </div>
    <template v-if="field.kind === 'select' && field.options">
      <div class="option-title">
        <strong>{{ t('devtools.formBuilder.options') }}</strong>
        <t-button theme="primary" variant="text" @click="field.options.push({label:'', value:''})"><template #icon><Plus /></template>{{ t('common.append') }}</t-button>
      </div>
      <TransitionGroup name="field-row">
        <div v-for="(option, i) in field.options" :key="editorRowKey(option)" class="option-row">
          <t-input v-native-field v-model="option.label" :placeholder="t('devtools.formBuilder.optionLabel')"
            :aria-label="t('devtools.formBuilder.optionLabel') + ' ' + (i + 1)" />
          <t-input v-native-field :model-value="String(option.value)" :placeholder="t('devtools.formBuilder.optionValue')"
            :aria-label="t('devtools.formBuilder.optionValue') + ' ' + (i + 1)" @update:model-value="option.value = $event" />
          <t-button theme="danger" variant="text" :aria-label="t('common.remove') + ' ' + (i + 1)" @click="field.options.splice(i, 1)"><template #icon><Delete /></template>{{ t('common.remove') }}</t-button>
        </div>
      </TransitionGroup>
    </template>
  </div>
</template>

<style scoped>
.properties { grid-template-columns: minmax(0, 1fr); }
.span-panel { display:grid; gap:8px; min-width:0; grid-template-columns:minmax(0,1fr); padding-block:12px; border-block:1px solid var(--hair); }
.span-heading {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:4px;
  font-size:var(--td-font-size-body-small); font-variant-numeric:tabular-nums; color:var(--muted);
}
.span-heading strong { font-size:var(--td-font-size-body-small); color:var(--text); }
.span-heading output { font-size:var(--td-font-size-body-small); font-weight:600; color:var(--accent); }
.span-controls { display:grid; grid-template-columns:minmax(0,1fr) 96px; gap:16px; align-items:center; padding-inline-start:8px; }
.span-controls .t-input-number { min-width:0; }
.span-controls :deep(.t-input) { padding-inline-start:4px; }
.span-ruler { display:grid; grid-template-columns:repeat(24,minmax(0,1fr)); gap:4px; margin-block:4px; }
.span-ruler span { height:4px; background:var(--td-component-border); border-radius:2px; transition:background-color var(--motion-fast); }
.span-ruler .filled { background:var(--accent); }
.span-presets { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:8px; }
.span-presets .t-button { margin:0; padding:4px; width:100%; height:auto; min-width:0; white-space:normal; line-height:1.25; font-size:var(--td-font-size-body-small); }
.span-presets .t-button:last-child { grid-column:1/-1; }
.span-presets :deep(.t-button > span) { flex-wrap:wrap; justify-content:center; gap:4px; min-width:0; }
.span-presets small { color:inherit; font-size:11px; opacity:.85; }
.span-presets .t-button[aria-pressed=false] {
  background:var(--panel); color:var(--text); border-color:var(--border);
}
.span-presets .t-button[aria-pressed=false]:hover { background:var(--hover); color:var(--accent); }
.span-presets .t-button[aria-pressed=true] { font-weight:600; }
.span-presets .t-button:focus-visible { outline:2px solid var(--accent); outline-offset:2px; }
.flags, .option-title { display: flex; flex-wrap: wrap; gap: 4px 12px; align-items: center; }
.flags :deep(.t-checkbox) { margin: 0; }
.option-title { justify-content: space-between; }
.limits :deep(.t-input-number) { width:100%; min-width:0; }
.limits, .option-row { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap:8px; }
.option-row { grid-template-columns: minmax(0, 1.3fr) minmax(0, 1fr) auto; }
.option-row .t-button { min-width: 32px; min-height: 32px; }
</style>
