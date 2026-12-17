<script setup>
import mouse from "./art/game/mouse.webp";
import mouseLeft from "./art/game/mouse-left.webp";
import mouseMiddle from "./art/game/mouse-middle.webp";
import mouseRight from "./art/game/mouse-right.webp";

// A key as the game's prompts draw one: a keycap with its name, or the mouse with the button lit. A mouse key has no
// letters, so it is read by its `label`.
const MICE = { mouse, "mouse-left": mouseLeft, "mouse-middle": mouseMiddle, "mouse-right": mouseRight };

defineProps({ name: { type: String, required: true }, label: { type: String, default: "" } });
</script>

<template>
  <kbd v-if="MICE[name]" class="rp-key rp-key--mouse" :aria-label="label" :title="label"><img :src="MICE[name]" alt=""></kbd>
  <kbd v-else class="rp-key">{{ name }}</kbd>
</template>
