// The window arrives as JSON: {notebooks: [{id, title}], open: {id, title, text} | null, price, gold, maxTitleLength,
// maxLength, maxLines}, again after every change. Buying or writing a notebook is answered with a line in the player's
// language and whether it went through.
export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onState: (handler) => readym.on("State", (json) => handler(JSON.parse(json))),
    onAnswer: (handler) => readym.on("Answer", handler),
    onClosed: (handler) => readym.on("Closed", handler),
    signalReady: () => readym.sendNotebookReady(),
    open: (id) => readym.sendNotebookOpen(id),
    create: (title) => readym.sendNotebookCreate(title),
    write: (id, text) => readym.sendNotebookWrite(id, text),
    close: () => readym.sendNotebookClose(),
  };
}
