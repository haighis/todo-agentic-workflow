<!--
  PriorityBadge — pill that surfaces a todo's priority.
  Wraps the existing <Pill> primitive so the variant tokens stay
  centralised. Only `high` ships with the accent treatment in the
  prototype; med/low render in the neutral pill style.
-->
<script setup lang="ts">
import Pill from './Pill.vue'
import IconFlag from '../icons/IconFlag.vue'

type Priority = 'low' | 'med' | 'high'

const props = defineProps<{
  priority: Priority
}>()

const variant = props.priority === 'high' ? 'accent' : undefined
const label =
  props.priority === 'high' ? 'High' : props.priority === 'med' ? 'Medium' : 'Low'
</script>

<template>
  <Pill :variant="variant">
    <IconFlag :size="11" />
    {{ label }}
  </Pill>
</template>
