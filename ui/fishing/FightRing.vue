<script setup>
import { computed } from "vue";

// Two rings open at the bottom, read clockwise: the line's tension outside, the fish's strength inside.
const props = defineProps({
  tension: { type: Number, required: true },
  warn: { type: Number, required: true },
  stamina: { type: Number, required: true },
  t: { type: Object, required: true },
});

const DEGREES = 360;
// The rings' opening, and where they begin: clockwise from three o'clock, as a circle is drawn.
const OPEN_DEGREES = 70;
const BEGINS_DEGREES = 90 + OPEN_DEGREES / 2;
const SWEEP = 1 - OPEN_DEGREES / DEGREES;
const TENSION_RADIUS = 43;
const STRENGTH_RADIUS = 31.5;
// The dark edge under a track runs a little past both its ends.
const EDGE_PAST = 2;

const clamp = (value) => Math.min(1, Math.max(0, value));
const round = (value) => Math.round(value * 10) / 10;

// The part of a ring between two shares of the gauge, as a circle of one dash.
function arc(radius, from, to, past = 0) {
  const turn = 2 * Math.PI * radius;
  const begins = clamp(from) * SWEEP * turn - past;
  const length = (clamp(to) - clamp(from)) * SWEEP * turn + 2 * past;
  return { cx: 50, cy: 50, r: radius, "stroke-dasharray": `${round(length)} ${round(turn)}`, "stroke-dashoffset": round(-begins) || 0 };
}

const red = computed(() => props.tension >= props.warn);
const tick = computed(() => `rotate(${round(BEGINS_DEGREES + 90 + clamp(props.warn) * SWEEP * DEGREES)} 50 50)`);
</script>

<template>
  <svg class="fishing-gauge" :class="{ 'fishing-gauge--red': red }" viewBox="0 0 100 100" data-gauge>
    <g :transform="`rotate(${BEGINS_DEGREES} 50 50)`">
      <circle class="fishing-gauge__edge fishing-gauge__edge--tension" v-bind="arc(TENSION_RADIUS, 0, 1, EDGE_PAST)" />
      <circle class="fishing-gauge__edge fishing-gauge__edge--strength" v-bind="arc(STRENGTH_RADIUS, 0, 1, EDGE_PAST)" />
      <g role="meter" :aria-label="t.tension" aria-valuemin="0" aria-valuemax="1" :aria-valuenow="tension" data-arc="tension">
        <circle class="fishing-gauge__track" v-bind="arc(TENSION_RADIUS, 0, 1)" data-track />
        <circle class="fishing-gauge__danger" v-bind="arc(TENSION_RADIUS, warn, 1)" data-danger />
        <circle class="fishing-gauge__tension" v-bind="arc(TENSION_RADIUS, 0, tension)" data-fill />
      </g>
      <g role="meter" :aria-label="t.stamina" aria-valuemin="0" aria-valuemax="1" :aria-valuenow="stamina" data-arc="strength">
        <circle class="fishing-gauge__track fishing-gauge__track--strength" v-bind="arc(STRENGTH_RADIUS, 0, 1)" data-track />
        <circle class="fishing-gauge__strength" v-bind="arc(STRENGTH_RADIUS, 0, stamina)" data-fill />
      </g>
    </g>
    <g :transform="tick" aria-hidden="true" data-tick>
      <line class="fishing-gauge__tick-edge" x1="50" y1="0" x2="50" y2="13.5" />
      <line class="fishing-gauge__tick" x1="50" y1="1" x2="50" y2="12.5" />
    </g>
  </svg>
</template>
