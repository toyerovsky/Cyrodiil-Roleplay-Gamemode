<script setup>
import { computed, onMounted, onUnmounted, ref } from "vue";
import { fill, usePageTexts } from "../shared/locale.js";

// The dungeon run's progress just over the game's health bar, only to be read: how many of its creatures are slain,
// then that the chest stands. It fades in when the count changes and out again when nothing has happened for a while.
const props = defineProps({ bridge: { type: Object, required: true } });

const { locale, t } = usePageTexts(props.bridge, "delve");

const BANNERS = ["Waiting", "Slain", "Open"];
const TIERS = ["Standard", "Epic", "Legendary"];
const WHOLE = 100;

// How long the bar stays after a change before it fades: longer for the clear, which is news.
const SHOWN_MS = 6000;
const SHOWN_OPEN_MS = 10000;

const progress = ref(null);
const shown = ref(false);
let fadeTimer = null;

const percent = computed(() => {
  const current = progress.value;
  if (!current) return 0;
  if (current.banner === "Open") return WHOLE;
  return current.creatures > 0 ? Math.round((current.slain / current.creatures) * WHOLE) : 0;
});

const line = computed(() => {
  const current = progress.value;
  if (!current) return "";
  const count = (value) => value.toLocaleString(locale.value);
  return fill(t.value[`banner.${current.banner}`], { slain: count(current.slain), total: count(current.creatures) });
});

const isSame = (before, after) =>
  before !== null && before.banner === after.banner && before.slain === after.slain
  && before.creatures === after.creatures && before.tier === after.tier;

function show(banner) {
  shown.value = true;
  clearTimeout(fadeTimer);
  fadeTimer = setTimeout(() => (shown.value = false), banner === "Open" ? SHOWN_OPEN_MS : SHOWN_MS);
}

function onProgress(banner, slain, creatures, tier) {
  if (!BANNERS.includes(banner) || !TIERS.includes(tier)) throw new Error(`A delve progress ${banner} of tier ${tier} is not known.`);
  const next = { banner, slain: Number(slain), creatures: Number(creatures), tier };
  const changed = !isSame(progress.value, next);
  progress.value = next;
  if (changed) show(banner);
}

function onHidden() {
  clearTimeout(fadeTimer);
  shown.value = false;
  progress.value = null;
}

onMounted(() => {
  props.bridge.onProgress(onProgress);
  props.bridge.onHidden(onHidden);
  props.bridge.signalReady();
});

onUnmounted(() => clearTimeout(fadeTimer));
</script>

<template>
  <div
    v-if="progress"
    class="delve rp-plate"
    :data-tier="progress.tier"
    :data-banner="progress.banner"
    :data-shown="shown"
    :lang="locale"
  >
    <p class="delve__line">{{ line }}</p>
    <div
      class="delve__bar"
      role="progressbar"
      :aria-label="line"
      aria-valuemin="0"
      :aria-valuemax="WHOLE"
      :aria-valuenow="percent"
    >
      <div class="delve__fill" :style="{ width: `${percent}%` }"></div>
    </div>
  </div>
</template>
