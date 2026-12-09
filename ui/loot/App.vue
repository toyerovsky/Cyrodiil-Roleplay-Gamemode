<script setup>
import { nextTick, onMounted, onUnmounted, ref, useTemplateRef } from "vue";
import { RpButton, RpIcon, RpPanel } from "../rp/index.js";
import { usePageTexts } from "../shared/locale.js";
import { isComposing, isHeldPress } from "../shared/press.js";
import { WARE_COLUMNS, WARE_ICONS } from "../trader/wares.js";

const props = defineProps({ bridge: { type: Object, required: true } });

const { locale, t } = usePageTexts(props.bridge, "loot");

const GOLD = "Gold001";
// The delve chest's share is shown on the quest journal's framed paper.
const DELVE = "DelveChest";

// The card as the server sent it: {source, prizes}. Null while none is shown.
const card = ref(null);
const panel = useTemplateRef("panel");

const iconOf = (prize) => WARE_ICONS[prize.id];
const iconStyle = (prize) => {
  const place = iconOf(prize);
  return { "--columns": WARE_COLUMNS, "--col": place % WARE_COLUMNS, "--row": Math.floor(place / WARE_COLUMNS) };
};
const count = (prize) => prize.count.toLocaleString(locale.value);

async function onState(shown) {
  card.value = shown;
  await nextTick();
  panel.value?.$el.querySelector('[data-action="close"]')?.focus();
}

function close() {
  card.value = null;
}

function leave() {
  if (!card.value) return;
  close();
  props.bridge.close();
}

function onKeydown(event) {
  if (!card.value || isComposing(event)) return;
  if (isHeldPress(event)) {
    event.preventDefault();
    return;
  }

  if (event.key !== "Escape") return;
  event.preventDefault();
  leave();
}

onMounted(() => {
  props.bridge.onState(onState);
  props.bridge.onClosed(close);
  window.addEventListener("keydown", onKeydown);
  props.bridge.signalReady();
});

onUnmounted(() => window.removeEventListener("keydown", onKeydown));
</script>

<template>
  <div v-if="card" class="loot">
    <RpPanel
      ref="panel"
      class="loot__panel"
      :class="{ 'loot__panel--delve': card.source === DELVE }"
      :title="t[`title.${card.source}`]"
    >
      <p class="loot__lead">{{ t.lead }}</p>

      <ul class="loot__prizes" :aria-label="t.prizes">
        <li
          v-for="(prize, index) in card.prizes"
          :key="`${prize.id}-${prize.rarity}`"
          class="loot__prize"
          :class="[`loot__prize--${prize.rarity.toLowerCase()}`, { 'loot__prize--best': index === 0 }]"
          :data-prize="prize.id"
          :data-rarity="prize.rarity"
        >
          <span v-if="prize.id === GOLD" class="loot__icon loot__icon--gold"><RpIcon name="coins" /></span>
          <span v-else-if="iconOf(prize) !== undefined" class="loot__icon loot__icon--ware" :style="iconStyle(prize)" />
          <span v-else class="loot__icon loot__icon--plain"><RpIcon name="question" /></span>
          <span class="loot__name">{{ prize.name }}</span>
          <span class="loot__count">{{ count(prize) }}</span>
          <span class="loot__rarity">{{ t[`rarity.${prize.rarity}`] }}</span>
        </li>
      </ul>

      <div class="loot__footer">
        <RpButton data-action="close" variant="primary" @click="leave">{{ t.close }}</RpButton>
      </div>
    </RpPanel>
  </div>
</template>
