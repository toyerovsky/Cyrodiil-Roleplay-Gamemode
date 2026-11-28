<script setup>
defineProps({ way: { type: String, required: true } });

const PATHS = {
  left: "M20 12H5M11 5l-7 7l7 7",
  right: "M4 12h15M13 5l7 7l-7 7",
};
</script>

<template>
  <svg class="fishing-lean" viewBox="0 0 24 24" aria-hidden="true" :data-lean="way">
    <path :d="PATHS[way]" />
  </svg>
</template>
