<script setup>
import { computed } from "vue";

const props = defineProps({ side: { type: String, required: true } });

// Clockwise from three o'clock, as the screen sees it: a dive away from the angler goes up it.
const DEGREES = Object.freeze({ right: 0, left: 180, away: 270 });
const RADII = [62, 69, 76];
const HALF_SPREAD_DEGREES = 21;

const paths = computed(() => RADII.map((radius) => `M${point(radius, -HALF_SPREAD_DEGREES)}A${radius} ${radius} 0 0 1 ${point(radius, HALF_SPREAD_DEGREES)}`));

function point(radius, offDegrees) {
  const angle = ((DEGREES[props.side] + offDegrees) * Math.PI) / 180;
  return `${Math.round(radius * Math.cos(angle) * 10) / 10} ${Math.round(radius * Math.sin(angle) * 10) / 10}`;
}
</script>

<template>
  <svg class="fishing-wake" viewBox="-84 -84 168 168" aria-hidden="true">
    <g :data-wake="side">
      <path v-for="path in paths" :key="`edge ${path}`" class="fishing-wake__edge" :d="path" />
      <path v-for="path in paths" :key="path" class="fishing-wake__ripple" :d="path" />
    </g>
  </svg>
</template>
