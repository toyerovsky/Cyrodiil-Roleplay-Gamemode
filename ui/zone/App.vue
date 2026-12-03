<script setup>
import { onMounted, onUnmounted, ref } from "vue";

// The zone's name, written by the server in the player's language: large on entering, then small over the compass.
const props = defineProps({ bridge: { type: Object, required: true } });

const BANNER = "banner";
const LABEL = "label";
const HEX_COLOR = /^#[0-9a-f]{6}$/i;

const locale = ref("en");
const zone = ref(null);
let entries = 0;
let settling = 0;

function enter(text, color, bannerMs) {
  clearTimeout(settling);
  const stays = Math.max(0, Number(bannerMs) || 0);
  entries += 1;
  zone.value = { text: String(text), color: HEX_COLOR.test(color) ? color : null, stage: stays > 0 ? BANNER : LABEL, entry: entries };
  if (stays > 0) settling = setTimeout(() => (zone.value = { ...zone.value, stage: LABEL }), stays);
}

function leave() {
  clearTimeout(settling);
  zone.value = null;
}

onMounted(() => {
  props.bridge.onLocale((value) => (locale.value = value));
  props.bridge.onEntered(enter);
  props.bridge.onLeft(leave);
  props.bridge.signalReady();
});

onUnmounted(() => clearTimeout(settling));
</script>

<template>
  <p
    v-if="zone"
    :key="zone.entry"
    class="zone"
    :class="`zone--${zone.stage}`"
    :style="zone.color ? { '--zone-color': zone.color } : null"
    :lang="locale"
    role="status"
    :data-stage="zone.stage"
  >{{ zone.text }}</p>
</template>
