<script setup>
import { computed, onMounted, onUnmounted, ref } from "vue";
import { fill, usePageTexts } from "../shared/locale.js";
import CatchCard from "./CatchCard.vue";
import { findCastCm, findPower, NEAREST_CAST_CM } from "./charge.js";
import { findCue, findTwitchTone } from "./cues.js";
import FightRing from "./FightRing.vue";
import FishWake from "./FishWake.vue";
import GearCorner from "./GearCorner.vue";
import LeanArrow from "./LeanArrow.vue";
import { CARD_SHOWN_MS, NIBBLE_SHOWN_MS, TWITCH_SHOWN_MS } from "./moments.js";
import { isHeld } from "./outcomes.js";

// Shown over the game, never taking the input: the server keeps every time and the game reads the keys.
const props = defineProps({ bridge: { type: Object, required: true } });

const PERCENT = 100;
const CM_IN_METRE = 100;
// Half metres: the cast's distance swings too fast to read finer.
const REACH_STEP_CM = 50;
// Where the float's marks stand while the float is out of the picture.
const UNSEEN_FLOAT = Object.freeze({ x: 0.5, y: 0.6 });
const FLOATING = new Set(["Waiting", "Bite", "Fight"]);

const { locale, t } = usePageTexts(props.bridge, "fishing");
const view = ref(null);
const anchor = ref(null);
const nibbling = ref(false);
// What the last twitch of the bait came to, for a moment, and whether the water is calm enough for the next.
const twitched = ref(null);
const calm = ref(false);
const card = ref(null);
const charging = ref(false);
const power = ref(0);
const timers = {};
let frame = 0;
let chargedFrom = 0;
let chargeUpMs = 0;
let cardOutstayed = false;

const stage = computed(() => view.value?.stage ?? null);
const fight = computed(() => (stage.value === "Fight" ? view.value.fight : null));
const outcome = computed(() => (stage.value === "Rest" ? view.value.outcome : null));

const cue = computed(() => fight.value && findCue(fight.value));

// Slack is reeled in only while the fish rests, so only then does the page warn of it.
const slack = computed(() => (fight.value && fight.value.pull === "Rest" && fight.value.slack > 0 ? fight.value.slack : 0));

// Whether a twitch may be made now, while one is on offer: the ring over the float says it.
const water = computed(() => {
  if (stage.value !== "Waiting" || !view.value.twitch || view.value.twitch.spent) return null;
  return calm.value ? "calm" : "troubled";
});

// Said over the float for a moment: a nibble, or what a twitch came to.
const said = computed(() => {
  if (stage.value !== "Waiting") return null;
  if (nibbling.value) return { id: "nibble", tone: "plain", text: t.value.nibble };
  if (!twitched.value) return null;

  return { id: twitched.value, tone: findTwitchTone(twitched.value), text: t.value[`twitch.${twitched.value}`] };
});

const legend = computed(() => {
  const space = (id) => ({ id, cap: t.value.key_space, label: t.value[`keys.${id}`] });
  const sides = (id) => ({ id, cap: t.value.key_sides, label: t.value[`keys.${id}`] });
  const stop = { id: "stop", cap: t.value.key_stop, label: t.value["keys.stop"] };
  switch (stage.value) {
    case "Aim":
      return [space("cast"), stop];
    case "Waiting":
      return view.value.twitch && !view.value.twitch.spent ? [sides("twitch"), stop] : [stop];
    case "Bite":
      return [space("strike")];
    case "Fight":
      return [space("reel"), sides("lean"), stop];
    case "Rest":
      return [...listCatchKeys(outcome.value), stop];
    default:
      return [stop];
  }
});

// While a catch is held up: Space casts again, and R lets a fish go for the xp the server names.
function listCatchKeys(ended) {
  if (!ended || !isHeld(ended.kind)) return [];

  const next = { id: "next", cap: t.value.key_space, label: t.value["keys.next"] };
  if (!(ended.releaseXp > 0)) return [next];

  const xp = ended.releaseXp.toLocaleString(locale.value);
  return [next, { id: "release", cap: t.value.key_release, label: fill(t.value["keys.release"], { xp }) }];
}

// The aim's mark is only where the cast would land. The float's marks are needed wherever the float is.
const place = computed(() => {
  if (stage.value === "Aim") return anchor.value;
  return FLOATING.has(stage.value) ? (anchor.value ?? UNSEEN_FLOAT) : null;
});
const markStyle = computed(() => ({ "--x": percent(place.value.x), "--y": percent(place.value.y) }));
const nearest = computed(() => formatMetres(NEAREST_CAST_CM));
const farthest = computed(() => formatMetres(view.value.rod.reachCm));
const reach = computed(() => {
  const cm = Math.round(findCastCm(power.value, view.value.rod.reachCm) / REACH_STEP_CM) * REACH_STEP_CM;
  return formatMetres(cm, 1);
});
const distance = computed(() => formatMetres(fight.value.distanceCm, 1));

function percent(share) {
  return `${Math.round(share * PERCENT * 10) / 10}%`;
}

function formatMetres(cm, leastDigits = 0) {
  const metres = (cm / CM_IN_METRE).toLocaleString(locale.value, { minimumFractionDigits: leastDigits, maximumFractionDigits: 1 });
  return fill(t.value.metres, { metres });
}

function later(name, ms, run) {
  clearTimeout(timers[name]);
  timers[name] = setTimeout(run, ms);
}

function swing() {
  power.value = findPower(performance.now() - chargedFrom, chargeUpMs);
  frame = requestAnimationFrame(swing);
}

function onCharge(held, upMs) {
  cancelAnimationFrame(frame);
  charging.value = held;
  if (!held) return;

  chargedFrom = performance.now();
  chargeUpMs = upMs;
  power.value = 0;
  frame = requestAnimationFrame(swing);
}

function isHoldingCatch() {
  return view.value?.stage === "Rest" && !!view.value.outcome && isHeld(view.value.outcome.kind);
}

function onState(json) {
  const next = JSON.parse(json);
  const before = view.value;
  view.value = next;
  if (next.stage === "Aim" && before?.stage !== "Aim" && !charging.value) power.value = 0;
  if (before && next.nibbles > before.nibbles) {
    nibbling.value = true;
    later("nibble", NIBBLE_SHOWN_MS, () => (nibbling.value = false));
  }

  // The server says with every view how long until the water is calm: the ring turns gold then.
  const twitch = next.stage === "Waiting" ? next.twitch : null;
  clearTimeout(timers.calm);
  calm.value = !!twitch && twitch.calmInMs <= 0;
  if (twitch && !calm.value) later("calm", twitch.calmInMs, () => (calm.value = true));
  if (twitch && before?.stage === "Waiting" && twitch.count > (before.twitch?.count ?? 0)) {
    twitched.value = twitch.last;
    later("twitch", TWITCH_SHOWN_MS, () => (twitched.value = null));
  } else if (!twitch) {
    twitched.value = null;
  }

  // A fish let go keeps its number: its card stays and says so.
  const ended = next.outcome;
  if (ended && (ended.number !== before?.outcome?.number || ended.kind !== before?.outcome?.kind)) {
    card.value = ended;
    cardOutstayed = false;
    later("card", CARD_SHOWN_MS, () => {
      cardOutstayed = true;
      if (!isHoldingCatch()) card.value = null;
    });
  }

  // The card leaves when the next cast lands, or once its time is up and the catch is held up no more.
  const landed = next.stage === "Waiting" && before && before.stage !== "Waiting";
  if (landed || (cardOutstayed && !isHoldingCatch())) {
    clearTimeout(timers.card);
    card.value = null;
  }
}

function onAnchor(x, y, shown) {
  anchor.value = shown ? { x, y } : null;
}

function onEnded() {
  cancelAnimationFrame(frame);
  Object.values(timers).forEach(clearTimeout);
  view.value = null;
  anchor.value = null;
  card.value = null;
  cardOutstayed = false;
  nibbling.value = false;
  twitched.value = null;
  calm.value = false;
  charging.value = false;
  power.value = 0;
}

onMounted(() => {
  props.bridge.onState(onState);
  props.bridge.onAnchor(onAnchor);
  props.bridge.onCharge(onCharge);
  props.bridge.onEnded(onEnded);
  props.bridge.signalReady();
});

onUnmounted(() => {
  cancelAnimationFrame(frame);
  Object.values(timers).forEach(clearTimeout);
});
</script>

<template>
  <div v-if="view" class="fishing" :lang="locale" :data-stage="stage">
    <div v-if="stage === 'Aim'" class="fishing__cast">
      <div class="fishing__power">
        <span class="fishing__power-end">{{ nearest }}</span>
        <div
          class="fishing__power-track"
          role="meter"
          :aria-label="t.power"
          aria-valuemin="0"
          aria-valuemax="1"
          :aria-valuenow="Math.round(power * PERCENT) / PERCENT"
          :class="{ 'fishing__power-track--charging': charging }"
        >
          <span class="fishing__power-fill" :style="{ transform: `scaleX(${power})` }"></span>
          <span class="fishing__power-tick" style="left: 25%"></span>
          <span class="fishing__power-tick" style="left: 50%"></span>
          <span class="fishing__power-tick" style="left: 75%"></span>
        </div>
        <span class="fishing__power-end">{{ farthest }}</span>
      </div>
      <p class="fishing__hint">{{ t.aim_hint }}</p>
    </div>

    <ul class="fishing__legend" :aria-label="t.title">
      <li v-for="key in legend" :key="key.id" class="fishing__legend-key" :data-key="key.id">
        <kbd>{{ key.cap }}</kbd>
        <span>{{ key.label }}</span>
      </li>
    </ul>

    <GearCorner :view="view" :t="t" :locale="locale" />

    <Transition name="fishing-card">
      <CatchCard v-if="card" :key="card.number" :card="card" :t="t" :locale="locale" />
    </Transition>

    <div
      v-if="place"
      class="fishing__mark"
      :class="[
        `fishing__mark--${stage.toLowerCase()}`,
        { 'fishing__mark--charging': charging && stage === 'Aim', [`fishing__mark--${water}`]: !!water },
      ]"
      :style="markStyle"
    >
      <FightRing v-if="fight" :tension="fight.tension" :warn="fight.tensionWarn" :stamina="fight.stamina" :t="t" />
      <span
        v-else-if="stage === 'Bite'"
        :key="view.bites"
        class="fishing__ring"
        :style="{ animationDuration: `${view.strikeWindowMs}ms` }"
        aria-hidden="true"
      ></span>
      <span v-else class="fishing__ring" aria-hidden="true"></span>
      <span v-if="stage === 'Waiting' && view.nibbles > 0" :key="view.nibbles" class="fishing__ripple" aria-hidden="true"></span>

      <span v-if="stage === 'Aim' && charging" class="fishing__spot fishing__spot--right">
        <span class="fishing__reach" data-reach>{{ reach }}</span>
      </span>

      <span v-if="stage === 'Waiting'" class="fishing__spot fishing__spot--over">
        <Transition name="fishing-say" mode="out-in">
          <span v-if="said" :key="said.id" class="fishing__say" :class="`fishing__say--${said.tone}`" role="status" :data-say="said.id">
            {{ said.text }}
          </span>
        </Transition>
      </span>

      <span v-if="stage === 'Bite'" class="fishing__spot fishing__spot--under">
        <span class="fishing__hold fishing__hold--do" data-cue="strike"><kbd>{{ t.key_space }}</kbd></span>
      </span>

      <template v-if="cue">
        <FishWake v-if="cue.wake" :side="cue.wake" />
        <FishWake v-if="cue.ahead" class="fishing-wake--coming" :side="cue.ahead.wake" />
        <span v-for="lean in [cue.lean, cue.ahead?.lean].filter(Boolean)" :key="lean.side" class="fishing__spot" :class="`fishing__spot--${lean.side}`">
          <span class="fishing__hold" :class="`fishing__hold--${lean.state}`" data-cue="lean" :data-state="lean.state" :data-side="lean.side">
            <kbd>{{ t[`key_${lean.key}`] }}</kbd>
            <LeanArrow :way="lean.side" />
          </span>
        </span>
        <span class="fishing__spot fishing__spot--under">
          <span v-if="slack" class="fishing__caption fishing__caption--slack" role="alert" data-caption="slack">
            <span>{{ t.slack }}</span>
            <span class="fishing__slack" aria-hidden="true"><span :style="{ width: percent(slack) }"></span></span>
          </span>
          <span v-else class="fishing__caption" data-caption="fish">
            <span class="fishing__feel" :class="`fishing__feel--${fight.feel.toLowerCase()}`">{{ t[`feel.${fight.feel}`] }}</span>
            <span aria-hidden="true">·</span>
            <span>{{ distance }}</span>
          </span>
          <span class="fishing__slot">
            <span v-if="cue.reel" class="fishing__hold" :class="`fishing__hold--${cue.reel}`" data-cue="reel">
              <kbd>{{ t.key_space }}</kbd>
            </span>
            <span
              v-else-if="cue.letGo || cue.ahead?.letGo"
              class="fishing__let-go"
              :class="{ 'fishing__let-go--early': !cue.letGo }"
              :data-cue="cue.letGo ? 'let-go' : 'let-go-early'"
            >
              <kbd class="fishing__crossed">{{ t.key_space }}</kbd>
              <span>{{ t.let_go }}</span>
            </span>
            <span v-else-if="cue.wake === 'away'" class="fishing__free" data-cue="free">{{ t.let_run }}</span>
          </span>
        </span>
      </template>
    </div>
  </div>
</template>
