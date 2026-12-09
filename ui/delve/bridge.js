// Progress: the run's state (Waiting before any creature showed, Slain while the chest is locked, Open once it is), its
// spawned creatures slain and in all, and the chest's tier (Standard, Epic, Legendary). Hidden: the share was taken or
// the character left the run.
export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onProgress: (handler) => readym.on("Progress", handler),
    onHidden: (handler) => readym.on("Hidden", handler),
    signalReady: () => readym.sendDelveReady(),
  };
}
