const ANSWER_MS = 50;
const BANNER_MS = 10_000;

// "": just entered, the large name. #label: long in the zone, the small name over the compass. #plain: a zone without a
// colour. #polish: Polish letters. #move: the large name for a second, to watch it go over the compass.
const SCENARIOS = {
  "": ["Great Forest, levels 11-13", "#f7b457", BANNER_MS],
  label: ["Great Forest, levels 11-13", "#f7b457", 0],
  plain: ["Shivering Isles, levels 20+", "", BANNER_MS],
  polish: ["Złote Wybrzeże, poziomy 18+", "#cf7fb6", BANNER_MS],
  move: ["Road to Cheydinhal, a safe road", "#a8cde6", 1000],
};

export function pretendGame(readym) {
  const zone = SCENARIOS[location.hash.slice(1)] ?? SCENARIOS[""];
  readym.onSend((name) => {
    if (name === "ZoneReady") setTimeout(() => readym.emit("Entered", ...zone), ANSWER_MS);
  });
}
