<script setup>
import seal from "./art/seal.webp";

// A trade permit's wax seal: white for the Imperial office's freelance permit, a merchant guild's in its city's colour.
defineProps({
  tier: { type: String, required: true, validator: (value) => ["Freelance", "Guild"].includes(value) },
  city: { type: String, default: "None" },
});
</script>

<template>
  <img :src="seal" alt="" class="rp-seal" :class="`rp-seal--${tier.toLowerCase()}`" :data-city="tier === 'Guild' ? city : undefined" />
</template>
