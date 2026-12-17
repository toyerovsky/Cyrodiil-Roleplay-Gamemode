// The card arrives as JSON when a goodie box or a delve chest gave something: {source, prizes: [{id, name, count,
// rarity}]}, the rarest first. The prizes are in the pack already, so the page only shows them, for a while, and takes
// no input. Faded: the player moved, so the card goes.
export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onState: (handler) => readym.on("State", (json) => handler(JSON.parse(json))),
    onFaded: (handler) => readym.on("Faded", handler),
    signalReady: () => readym.sendLootReady(),
  };
}
