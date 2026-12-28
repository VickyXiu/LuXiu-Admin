<script setup lang="ts">
import { computed } from 'vue'
import { ElButton, ElCheckbox, ElInput, ElInputNumber, ElOption, ElSlider } from 'element-plus'
import { Delete, Grid, Plus } from '@element-plus/icons-vue'
import ElSelect from '../../../components/AdaptiveSelect'
import { formColumns, validSpan } from '../../../components/formGrid'
import { t } from '../../localization/locale'
import { fieldKinds } from '../fieldKinds'
import { changeKind, newOption, type BuilderField } from '../formSchema'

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
  <div class="form-grid properties">
    <label>{{ t('devtools.formBuilder.label') }}
      <el-input v-model="field.label" :aria-label="t('devtools.formBuilder.label')" />
    </label>
    <label>{{ t('devtools.formBuilder.key') }}
      <el-input v-model="field.key" :aria-label="t('devtools.formBuilder.key')" />
    </label>
    <label>{{ t('devtools.formBuilder.kind') }}
      <el-select :model-value="field.kind" :aria-label="t('devtools.formBuilder.kind')" @change="value => changeKind(field, value)">
        <el-option v-for="(name, kind) in fieldKinds" :key="kind" :value="kind" :label="t(name)" />
      </el-select>
    </label>
    <section class="span-panel" :aria-label="t('devtools.formBuilder.span')">
      <div class="span-heading">
        <strong>{{ t('devtools.formBuilder.span') }}</strong>
        <output>{{ Math.round(span / formColumns * 1000) / 10 }}%</output>
      </div>
      <div class="span-controls">
        <el-slider :model-value="span" :min="1" :max="formColumns" :step="1" :aria-label="t('devtools.formBuilder.span')"
          @update:model-value="setSpan" />
        <el-input-number :model-value="span" :min="1" :max="formColumns" :step="1" :precision="0" step-strictly
          controls-position="right" :aria-label="t('devtools.formBuilder.span')" @update:model-value="setSpan" />
      </div>
      <div class="span-ruler" aria-hidden="true">
        <span v-for="n in formColumns" :key="n" :class="{ filled:n <= span }" />
      </div>
      <div class="span-heading">
        <span>{{ t('devtools.formBuilder.spanPresets') }}</span>
        <span>{{ span }} / {{ formColumns }}</span>
      </div>
      <div class="span-presets">
        <el-button v-for="[count, ratio] in presets" :key="count" :icon="Grid" :aria-pressed="span === count"
          :type="span === count ? 'primary' : undefined" plain @click="setSpan(count)">
          <span>{{ t('devtools.formBuilder.spanColumns', { count }) }}</span>
          <small>{{ ratio || t('devtools.formBuilder.fullRow') }}</small>
        </el-button>
      </div>
    </section>
    <div class="flags">
      <el-checkbox v-model="field.required">{{ t('form.requiredLabel') }}</el-checkbox>
      <el-checkbox v-if="field.kind === 'select' || field.kind === 'user'" v-model="field.multiple">{{ t('devtools.formBuilder.multiple') }}</el-checkbox>
    </div>
    <label v-if="field.kind !== 'switch'">{{ t('devtools.formBuilder.placeholder') }}
      <el-input v-model="field.placeholder" :aria-label="t('devtools.formBuilder.placeholder')" />
    </label>
    <label>{{ t('devtools.formBuilder.help') }}
      <el-input v-model="field.help" :aria-label="t('devtools.formBuilder.help')" />
    </label>
    <div v-if="field.kind === 'integer'" class="limits">
      <label>{{ t('devtools.formBuilder.min') }}
        <el-input-number :model-value="field.min" @update:model-value="limit('min', $event)"
          :aria-label="t('devtools.formBuilder.min')" :controls="false" :precision="0" />
      </label>
      <label>{{ t('devtools.formBuilder.max') }}
        <el-input-number :model-value="field.max" @update:model-value="limit('max', $event)"
          :aria-label="t('devtools.formBuilder.max')" :controls="false" :precision="0" />
      </label>
    </div>
    <template v-if="field.kind === 'select' && field.options">
      <div class="option-title">
        <strong>{{ t('devtools.formBuilder.options') }}</strong>
        <el-button link type="primary" :icon="Plus" @click="field.options.push(newOption(field.options))">{{ t('common.append') }}</el-button>
      </div>
      <div v-for="(option, i) in field.options" :key="i" class="option-row">
        <el-input v-model="option.label" :placeholder="t('devtools.formBuilder.optionLabel')"
          :aria-label="t('devtools.formBuilder.optionLabel') + ' ' + (i + 1)" />
        <el-input :model-value="String(option.value)" :placeholder="t('devtools.formBuilder.optionValue')"
          :aria-label="t('devtools.formBuilder.optionValue') + ' ' + (i + 1)" @update:model-value="option.value = $event" />
        <el-button link type="danger" :icon="Delete" :aria-label="t('common.remove') + ' ' + (i + 1)" @click="field.options.splice(i, 1)">{{ t('common.remove') }}</el-button>
      </div>
    </template>
  </div>
</template>

<style scoped>
.properties { grid-template-columns: minmax(0, 1fr); gap: 13px; }
.span-panel { display:grid; gap:8px; min-width:0; grid-template-columns:minmax(0,1fr); padding-block:12px; border-block:1px solid var(--hair); }
.span-heading { display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:4px; font-size:12px; color:var(--muted); font-variant-numeric:tabular-nums; }
.span-heading strong { font-size:13px; color:var(--text); }
.span-heading output { font-size:13px; font-weight:600; color:var(--accent); }
.span-controls { display:grid; grid-template-columns:minmax(0,1fr) 80px; gap:16px; align-items:center; padding-inline-start:9px; }
.span-controls .el-input-number { min-width:0; }
.span-controls :deep(.el-input__wrapper) { padding-inline-start:6px; }
.span-ruler { display:grid; grid-template-columns:repeat(24,minmax(0,1fr)); gap:2px; margin-block:2px 5px; }
.span-ruler span { height:6px; background:var(--el-fill-color-darker); border-radius:2px; transition:background-color var(--motion-fast); }
.span-ruler .filled { background:var(--accent); }
.span-presets { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:6px; }
.span-presets .el-button { margin:0; padding:5px 2px; width:100%; height:auto; min-width:0; white-space:normal; line-height:1.25; font-size:12px; }
.span-presets .el-button:last-child { grid-column:1/-1; }
.span-presets :deep(.el-button > span) { flex-wrap:wrap; justify-content:center; gap:1px 5px; min-width:0; }
.span-presets small { color:inherit; font-size:11px; opacity:.85; }
.span-presets [aria-pressed=true] { border-color:var(--accent); font-weight:600; }
.flags, .option-title { display: flex; flex-wrap: wrap; gap: 4px 12px; align-items: center; }
.flags :deep(.el-checkbox) { margin: 0; }
.option-title { justify-content: space-between; }
.limits, .option-row { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px; }
.option-row { grid-template-columns: minmax(0, 1.3fr) minmax(0, 1fr) auto; }
.option-row .el-button { min-width: 30px; min-height: 32px; }
</style>
