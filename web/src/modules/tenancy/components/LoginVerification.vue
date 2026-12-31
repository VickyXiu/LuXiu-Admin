<script setup lang="ts">
import { h, ref, watch } from 'vue'
import { Button as TButton, Input as TInput } from 'tdesign-vue-next'
import { ArrowLeftIcon, ArrowRightIcon, BuildingIcon, KeyIcon } from 'tdesign-icons-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../composables/sessionStore'

const props = defineProps<{ busy: boolean }>()
const emit = defineEmits<{ submit: [value: number | string]; back: [] }>()
const session = useSessionStore()
const code = ref('')
const invalid = ref(false)
const input = ref<{ focus: () => void }>()
watch(() => session.loginStep, () => {
  code.value = ''
  invalid.value = false
}, { flush: 'sync' })
function submit(index?: number) {
  if (props.busy || !session.loginStep) return
  if (index === undefined && !/^[0-9]{6}$/.test(code.value)) {
    invalid.value = true
    input.value?.focus()
    return
  }
  emit('submit', index ?? code.value)
  code.value = ''
}
</script>

<template>
  <section v-if="session.loginStep" class="login-verification min-w-0" :aria-busy="busy">
    <header class="login-heading">
      <h2>{{ t(session.loginStep.kind === 'tenant' ? 'identity.login.chooseVerifiedTenant' : 'identity.login.authenticatorTitle') }}</h2>
    </header>
    <div v-if="session.loginStep.kind === 'tenant'" class="grid min-w-0 gap-3">
      <p class="muted">{{ t('identity.login.verifiedTenantHint') }}</p>
      <t-button v-for="(name, index) in session.loginStep.names" :key="index" class="workspace-choice"
        variant="outline" theme="default" :disabled="busy" @click="submit(index)">
        <template #icon><BuildingIcon /></template>{{ name }}
      </t-button>
    </div>
    <form v-else class="login-form grid" novalidate @submit.prevent="submit()" @keydown.enter.prevent="submit()">
      <div class="login-field feedback-field" :class="{ 'has-error': invalid }">
        <t-input v-native-field="'login-totp'" ref="input" v-model="code" type="text" inputmode="numeric"
          autocomplete="one-time-code" :maxlength="6" required autofocus :disabled="busy"
          :prefix-icon="() => h(KeyIcon)" :placeholder="t('identity.login.authenticatorCode')"
          :aria-label="t('identity.login.authenticatorCode')" :aria-invalid="invalid"
          :aria-describedby="invalid ? 'login-totp-error' : undefined" @change="invalid = false" />
        <p v-if="invalid" id="login-totp-error" class="field-error" role="alert">{{ t('identity.login.enterAuthenticatorCode') }}</p>
      </div>
      <t-button type="submit" theme="primary" class="login-submit" :loading="busy">
        <template #icon><ArrowRightIcon /></template>{{ t('identity.login.submit') }}
      </t-button>
    </form>
    <t-button class="mt-3" theme="default" variant="text" :disabled="busy" @click="emit('back')">
      <template #icon><ArrowLeftIcon /></template>{{ t('wave.backLogin') }}
    </t-button>
  </section>
</template>

<style scoped>
.workspace-choice.t-button {
  width: 100%; min-width: 0; height: auto; padding-block: 12px;
  justify-content: flex-start; white-space: normal; text-align: start;
}
.workspace-choice :deep(.t-button__text) { white-space: normal; overflow-wrap: anywhere; min-width: 0; }
</style>
