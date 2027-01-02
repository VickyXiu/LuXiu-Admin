<script setup lang="ts">
defineProps<{
  items: Array<{ label: string; value: string; note?: string; ratio?: number | null }>
}>()
</script>

<template>
  <dl class="monitor-stats">
    <div v-for="item in items" :key="item.label" class="panel reading">
      <dt>{{ item.label }}</dt>
      <dd>
        <bdi>{{ item.value }}</bdi>
        <div v-if="item.ratio != null && item.ratio >= 0" class="track" aria-hidden="true">
          <span :style="{ width: Math.min(1, item.ratio) * 100 + '%' }" />
        </div>
        <small v-if="item.note">{{ item.note }}</small>
      </dd>
    </div>
  </dl>
</template>

<style scoped>
.monitor-stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(152px, 100%), 1fr)); gap: 12px; margin: 0; }
.reading { padding: 12px 16px; line-height: 1.4; margin: 0; overflow-wrap: anywhere; }
dt, small { color: var(--muted); font-size: var(--td-font-size-body-small); }
dd { display: grid; gap: 4px; margin: 4px 0 0; font-variant-numeric: tabular-nums; }
bdi { font-weight: 600; font-size: clamp(18px, 1.4vw, 22px); line-height: 1.2; }
.track { height: 6px; border-radius: 8px; background: var(--tint); }
.track span { display: block; height: 100%; border-radius: inherit; background: var(--action); }
@media (max-width: 580px) {
  .monitor-stats { grid-template-columns: repeat(2, minmax(0,1fr)); gap: 8px; }
  .reading { padding: 12px; }
  .reading:last-child:nth-child(odd) { grid-column: span 2; }
}
</style>
