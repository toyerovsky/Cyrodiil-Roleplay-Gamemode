<script setup>
import { computed, ref } from "vue";
import { RpButton, RpField } from "../rp/index.js";
import { fill } from "../shared/locale.js";

// Every plot beside the one picked: who owns it, its terms, who builds there, and the staff's buttons for each. The list
// is read from the server when the tab opens and after every command, so the card shows the plot as it is now.
const props = defineProps({
  plots: { type: Array, default: null },
  t: { type: Object, required: true },
  locale: { type: String, required: true },
  may: { type: Function, required: true },
  can: { type: Function, required: true },
});

const emit = defineEmits(["act"]);

const query = ref("");
const selected = ref(null);

const shown = computed(() => {
  const text = query.value.trim().toLocaleLowerCase(props.locale);
  return props.plots.filter(
    (plot) =>
      text === "" ||
      `#${plot.id}` === text ||
      String(plot.id) === text ||
      (plot.ownerName ?? "").toLocaleLowerCase(props.locale).includes(text) ||
      plot.builders.some((builder) => builder.name.toLocaleLowerCase(props.locale).includes(text)),
  );
});

const card = computed(() => props.plots?.find((plot) => plot.id === selected.value) ?? null);

const ownerOf = (plot) =>
  plot.owner !== null ? plot.ownerName ?? `#${plot.owner}` : plot.forSale ? props.t["plots.for_sale"] : props.t["plots.not_for_sale"];

const factsOf = (plot) =>
  fill(props.t["plots.facts"], {
    kind: props.t[`plots.kind.${plot.kind}`],
    width: plot.width,
    depth: plot.depth,
    metres: plot.heightMetres,
    pieces: plot.pieces,
  });

const act = (action, values = {}) => emit("act", action, { id: card.value.id, ...values }, fill(props.t["plots.name"], { id: card.value.id }));
</script>

<template>
  <p v-if="!plots" class="admin__note" role="status">{{ t.loading }}</p>
  <div v-else class="admin-plots">
    <section class="admin-plots__list" :aria-label="t['plots.list']">
      <RpField v-model="query" :label="t['plots.search']" type="search" data-field="plot-search" />
      <ul v-if="shown.length" class="admin-plots__rows">
        <li v-for="plot in shown" :key="plot.id">
          <button
            type="button"
            class="admin-plot"
            :class="{ 'admin-plot--on': plot.id === selected }"
            :aria-pressed="plot.id === selected"
            :data-plot="plot.id"
            @click="selected = plot.id"
          >
            <span class="admin-plot__number">#{{ plot.id }}</span>
            <span class="admin-plot__owner">{{ ownerOf(plot) }}</span>
            <span class="admin-plot__meta">{{ factsOf(plot) }}</span>
          </button>
        </li>
      </ul>
      <p v-else class="admin__note">{{ plots.length ? t["plots.none_found"] : t["plots.none"] }}</p>
    </section>

    <p v-if="!card" class="admin__note">{{ t["plots.pick"] }}</p>
    <section v-else class="admin-plots__card" :aria-label="fill(t['plots.name'], { id: card.id })" :data-card="card.id">
      <h3 class="admin-plots__title">{{ fill(t["plots.name"], { id: card.id }) }}</h3>
      <p class="admin-plots__where">{{ fill(t["plots.where"], { area: card.area, x: card.tileX, y: card.tileY }) }}</p>
      <p class="admin-plots__where">{{ factsOf(card) }}</p>
      <div class="admin-chips">
        <RpButton :disabled="!can('plotGo')" data-action="plotGo" @click="act('plotGo')">{{ t["action.plotGo"] }}</RpButton>
        <RpButton :disabled="!can('plotRemove')" data-action="plotRemove" @click="act('plotRemove')">{{ t["action.plotRemove"] }}</RpButton>
      </div>

      <h4 class="admin__heading">{{ t["plots.owner"] }}</h4>
      <p class="admin-plots__line" data-owner>{{ ownerOf(card) }}</p>
      <div class="admin-chips">
        <RpButton :disabled="!can('plotOwner')" data-action="plotOwner" @click="act('plotOwner')">{{ t["action.plotOwner"] }}</RpButton>
        <RpButton v-if="card.owner !== null" :disabled="!can('plotOwnerNone')" data-action="plotOwnerNone" @click="act('plotOwnerNone')">
          {{ t["action.plotOwnerNone"] }}
        </RpButton>
        <RpButton
          v-if="card.owner === null"
          :disabled="!can(card.forSale ? 'plotSaleOff' : 'plotSaleOn')"
          :data-action="card.forSale ? 'plotSaleOff' : 'plotSaleOn'"
          @click="act(card.forSale ? 'plotSaleOff' : 'plotSaleOn')"
        >
          {{ t[card.forSale ? "action.plotSaleOff" : "action.plotSaleOn"] }}
        </RpButton>
      </div>

      <h4 class="admin__heading">{{ t["plots.terms"] }}</h4>
      <p class="admin-plots__line" data-terms>{{ fill(t["plots.terms_line"], { price: card.price, tax: card.weeklyTax }) }}</p>
      <div class="admin-chips">
        <RpButton :disabled="!can('plotTerms')" data-action="plotTerms" @click="act('plotTerms', { start: { price: String(card.price), tax: String(card.weeklyTax) } })">
          {{ t["action.plotTerms"] }}
        </RpButton>
        <RpButton :disabled="!can('plotHeight')" data-action="plotHeight" @click="act('plotHeight', { start: { metres: String(card.heightMetres) } })">
          {{ t["action.plotHeight"] }}
        </RpButton>
        <RpButton
          :disabled="!can('plotKind')"
          data-action="plotKind"
          @click="act('plotKind', { kind: card.kind === 'Residential' ? 'industrial' : 'residential' })"
        >
          {{ t[card.kind === "Residential" ? "action.plotKindIndustrial" : "action.plotKindResidential"] }}
        </RpButton>
      </div>

      <h4 class="admin__heading">{{ t["plots.builders"] }}</h4>
      <ul v-if="card.builders.length" class="admin-plots__builders">
        <li v-for="builder in card.builders" :key="builder.character" class="admin-plots__builder" :data-builder="builder.character">
          <span>{{ builder.name }}</span>
          <RpButton :disabled="!can('plotBuilderRemove')" data-action="plotBuilderRemove" @click="act('plotBuilderRemove', { builder: builder.character })">
            {{ t["action.plotBuilderRemove"] }}
          </RpButton>
        </li>
      </ul>
      <p v-else class="admin__note" data-builders-none>{{ t["plots.no_builders"] }}</p>
      <div class="admin-chips">
        <RpButton :disabled="!can('plotBuilderAdd')" data-action="plotBuilderAdd" @click="act('plotBuilderAdd')">{{ t["action.plotBuilderAdd"] }}</RpButton>
        <RpButton
          v-if="card.owner !== null"
          :disabled="!can(card.sharedWithFaction ? 'plotShareOff' : 'plotShareOn')"
          :data-action="card.sharedWithFaction ? 'plotShareOff' : 'plotShareOn'"
          @click="act(card.sharedWithFaction ? 'plotShareOff' : 'plotShareOn')"
        >
          {{ t[card.sharedWithFaction ? "action.plotShareOff" : "action.plotShareOn"] }}
        </RpButton>
      </div>
      <p class="admin__note">{{ card.owner === null ? t["plots.event_hint"] : card.sharedWithFaction ? t["plots.shared"] : t["plots.not_shared"] }}</p>
    </section>
  </div>
</template>
