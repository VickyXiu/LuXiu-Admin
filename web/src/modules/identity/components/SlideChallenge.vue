<script setup lang="ts">
import { Slider as TSlider } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { ChevronRightDoubleIcon as DArrowRight, CheckCircleFilledIcon as CircleCheckFilled } from 'tdesign-icons-vue-next'
import { useEventListener } from '@vueuse/core'
import type { CaptchaImage, CaptchaPoint } from '../../../types/v1.generated'
import { t } from '../../localization/messages'

const props = defineProps<{ puzzle: CaptchaImage; state: string }>()
const emit = defineEmits<{ verify: [points: CaptchaPoint[]]; failed: [] }>()
const board = ref<HTMLElement>()
const runway = ref<HTMLElement>()
const x = ref(0)
const width = computed(() => props.puzzle.backgroundWidth!)
const height = computed(() => props.puzzle.backgroundHeight!)
const max = computed(() => width.value - props.puzzle.sliderWidth!)
const pieceWidth = computed(() => props.puzzle.sliderWidth! / width.value * 100 + '%')
let start: PointerEvent | undefined
let scaleX = 0
let scaleY = 0
let points: Required<CaptchaPoint>[] = []

// TDesign manages the thumb. Capture real pointer movement, including vertical drift, in source pixels.
function begin(event: PointerEvent) {
  if (props.state !== 'ready' || start || event.button !== 0) return
  const travel = runway.value?.getBoundingClientRect().width
  const imageHeight = board.value?.getBoundingClientRect().height
  if (!travel || !imageHeight) return
  start = event
  // The fixed-size handle and the server-provided puzzle piece have different travel distances.
  scaleX = max.value / travel
  scaleY = height.value / imageHeight
  points = [{ x: 0, y: 0, t: 0 }]
}
function sample(event: PointerEvent, final = false) {
  if (!start || event.pointerId !== start.pointerId) return
  const t = Math.round(event.timeStamp - start.timeStamp)
  if (!final && (points.length >= 1199 || t <= points[points.length - 1].t)) return
  points.push({
    x: Math.max(0, Math.min(max.value, Math.round((event.clientX - start.clientX) * scaleX))),
    y: Math.round((event.clientY - start.clientY) * scaleY),
    t,
  })
}
useEventListener(window, 'pointermove', event => {
  if (!start) return
  const events = event.getCoalescedEvents?.()
  if (events?.length) events.forEach(point => sample(point))
  else sample(event)
})
useEventListener(window, 'pointerup', event => {
  if (!start || event.pointerId !== start.pointerId) return
  sample(event, true)
  start = undefined
  x.value = points[points.length - 1].x
  emit('verify', points)
})
useEventListener(window, 'pointercancel', event => {
  if (start && event.pointerId === start.pointerId) {
    start = undefined
    x.value = 0
  }
})
</script>

<template>
  <div class="slide-challenge" dir="ltr">
    <div ref="board" class="puzzle" :style="{ aspectRatio: width + '/' + height }">
      <img :src="puzzle.imageBase64!" alt="" draggable="false" @error="emit('failed')" />
      <img :src="puzzle.sliderImageBase64!" alt="" draggable="false" @error="emit('failed')"
        :style="{ width: pieceWidth, height: puzzle.sliderHeight! / height * 100 + '%',
          top: puzzle.sliderY! / height * 100 + '%', left: x / width * 100 + '%' }" />
    </div>
    <div class="slide-track" :class="state" @pointerdown.capture="begin">
      <div ref="runway" class="slide-runway">
        <t-slider v-model="x" :max="max" :disabled="state !== 'ready'" :tooltip-props="{ visible:false }" :aria-label="t('identity.login.slide')" />
        <span v-if="state !== 'verified'" class="handle-icon" :style="{ left: x / max * 100 + '%' }" aria-hidden="true">
          <span><DArrowRight /></span>
        </span>
      </div>
      <span v-if="state === 'verified'" class="slide-label" role="status">
        <span><CircleCheckFilled /></span>{{ t('identity.login.verified') }}
      </span>
      <span v-else-if="!x" class="slide-label" aria-hidden="true">{{ t('identity.login.slide') }}</span>
    </div>
  </div>
</template>

<style scoped>
.puzzle { position:relative; overflow:hidden; border-radius:8px; background:var(--lx-surface-subtle); user-select:none }
.puzzle img { position:absolute; width:100%; height:100%; pointer-events:none }
.slide-track {
  --handle:48px;
  margin-top:16px;
  position:relative;
  padding-inline:calc(var(--handle) / 2);
  border-radius:8px;
  background:var(--sub);
  box-shadow:inset 0 0 0 1px var(--hair);
  user-select:none;
  pointer-events:none;
}
.slide-runway { position:relative }
.slide-track :deep(.t-slider) {
  height:40px; padding:0; margin:0;
}
.slide-track :deep(.t-slider__track) { background:var(--lx-accent-ring); height:40px; top:0 }
.slide-track :deep(.t-slider__rail) { background:transparent }
.slide-track::before {
  content:'';
  position:absolute;
  inset:0 auto 0 0;
  width:calc(var(--handle) / 2);
  border-radius:8px 0 0 8px;
  background:var(--lx-accent-ring);
}
.slide-track :deep(.t-slider__button-wrapper) { width:var(--handle); height:40px; touch-action:none }
.slide-track :deep(.t-slider__button-wrapper::after) { display:none }
.slide-track.ready :deep(.t-slider__button-wrapper) { pointer-events:auto }
.slide-track :deep(.t-slider__button) {
  display:block;
  width:100%;
  height:100%;
  border:none;
  border-radius:8px;
  background:var(--lx-accent);
  transform:none;
}
.slide-label,.handle-icon {
  display:flex;
  align-items:center;
  justify-content:center;
  gap:4px;
  position:absolute;
  inset:0;
  color:var(--lx-ink-secondary);
  font-size:13px;
}
.slide-label { padding-inline:calc(var(--handle) + 8px) 12px; text-align:center; line-height:1.2 }
.verified .slide-label { padding-inline:12px }
.handle-icon { z-index:2; width:var(--handle); transform:translateX(-50%); color:var(--lx-accent-ink); font-size:20px }
.verified :deep(.t-slider),.verified::before { visibility:hidden }
.verified { background:var(--td-success-color-1); box-shadow:inset 0 0 0 1px var(--td-success-color-1) }
.verified .slide-label { color:var(--td-success-color); font-weight:600 }
.failed :deep(.t-slider__button) { background:var(--td-error-color) }
@media (prefers-reduced-motion:no-preference) {
  .failed { animation:shake var(--motion-slow) ease-out }
  @keyframes shake { 25% { transform:translateX(-4px) } 55% { transform:translateX(4px) } }
}
</style>
