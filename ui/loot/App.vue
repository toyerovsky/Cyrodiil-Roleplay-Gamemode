<script setup>
import { onMounted, onUnmounted, ref } from "vue";
import { RpIcon, RpPanel } from "../rp/index.js";
import { usePageTexts } from "../shared/locale.js";
import { WARE_COLUMNS, WARE_ICONS } from "../trader/wares.js";

const props = defineProps({ bridge: { type: Object, required: true } });

const { locale, t } = usePageTexts(props.bridge, "loot");

const GOLD = "Gold001";
// The delve chest's share is shown on the quest journal's framed paper.
const DELVE = "DelveChest";

// How long a card stays before it fades. The page holds no input, so it goes by itself.
const SHOWN_MS = 10_000;

// The card as the server sent it: {source, prizes}. Null while none is shown.
const card = ref(null);
let hideTimer = 0;

const iconOf = (prize) => WARE_ICONS[prize.id];
const iconStyle = (prize) => {
  const place = iconOf(prize);
  return { "--columns": WARE_COLUMNS, "--col": place % WARE_COLUMNS, "--row": Math.floor(place / WARE_COLUMNS) };
};
const count = (prize) => prize.count.toLocaleString(locale.value);

// A new card replaces the one shown and starts its time again.
function onState(shown) {
  card.value = shown;
  clearTimeout(hideTimer);
  hideTimer = setTimeout(() => {
    card.value = null;
  }, SHOWN_MS);
}

// The player moved: the card goes before its time.
function fade() {
  clearTimeout(hideTimer);
  card.value = null;
}

onMounted(() => {
  props.bridge.onState(onState);
  props.bridge.onFaded(fade);
  props.bridge.signalReady();
});

onUnmounted(() => clearTimeout(hideTimer));
</script>

<template>
  <Transition name="loot-fade">
  <div v-if="card" class="loot">
    <RpPanel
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
    </RpPanel>
  </div>
  </Transition>
</template>
