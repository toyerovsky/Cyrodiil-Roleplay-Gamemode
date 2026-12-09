const ANSWER_MS = 50;

// "": a standard chest, 3 of 12 creatures slain. #waiting: no creature showed yet. #epic: an epic chest almost cleared.
// #open: a legendary chest, the dungeon clear. #polish: Polish letters. #many: three-figure counts.
const SCENARIOS = {
  "": ["Slain", 3, 12, "Standard", "en"],
  waiting: ["Waiting", 0, 0, "Standard", "en"],
  epic: ["Slain", 11, 12, "Epic", "en"],
  open: ["Open", 12, 12, "Legendary", "en"],
  polish: ["Slain", 5, 14, "Epic", "pl"],
  many: ["Slain", 118, 240, "Legendary", "en"],
};

export function pretendGame(readym) {
  const [banner, slain, creatures, tier, locale] = SCENARIOS[location.hash.slice(1)] ?? SCENARIOS[""];
  readym.onSend((name) => {
    if (name !== "DelveReady") return;
    setTimeout(() => {
      readym.emit("Locale", locale);
      readym.emit("Progress", banner, slain, creatures, tier);
    }, ANSWER_MS);
  });
}
