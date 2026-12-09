// The card arrives as JSON when a goodie box or a delve chest gave something: {source, prizes: [{id, name, count,
// rarity}]}, the rarest first. The prizes are in the pack already, so the page only shows them.
export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onState: (handler) => readym.on("State", (json) => handler(JSON.parse(json))),
    onClosed: (handler) => readym.on("Closed", handler),
    signalReady: () => readym.sendLootReady(),
    close: () => readym.sendLootClose(),
  };
}
