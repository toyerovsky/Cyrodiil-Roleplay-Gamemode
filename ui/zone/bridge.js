// Entered: the zone's name with its levels, its colour on the map (#rrggbb or empty) and for how many ms the name stays
// large. Left: the character is where no zone is.
export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onEntered: (handler) => readym.on("Entered", handler),
    onLeft: (handler) => readym.on("Left", handler),
    signalReady: () => readym.sendZoneReady(),
  };
}
