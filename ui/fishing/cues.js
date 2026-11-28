// The side of the float a pull's wake is drawn on.
const WAKES = Object.freeze({ Rest: null, Left: "left", Right: "right", Away: "away" });
// A run's answer: the lean (the other one gives the fish its strength back), its key and the key's side of the float.
const ANSWERS = Object.freeze({
  Left: { lean: 1, key: "d", side: "right" },
  Right: { lean: -1, key: "a", side: "left" },
});
const TWITCH_TONES = Object.freeze({ Drew: "good", Provoked: "good", Troubled: "bad", Spooked: "bad" });

// lean: the key that answers a run. reel: Space under the ring. letGo: Space is held into a run or a dive.
export function findCue(line) {
  const wake = findWake(line.pull);
  const answer = ANSWERS[line.pull];
  const ahead = line.coming === null ? null : findAhead(line);
  return {
    wake,
    lean: answer ? toLean(answer, findLeanState(line.lean, answer.lean)) : null,
    reel: findReel(line, ahead),
    letGo: line.pull !== "Rest" && line.reeling,
    ahead,
  };
}

// The run or the dive the fish turns to next. letGo: Space reels the resting fish and will have to be let go.
function findAhead(line) {
  const wake = findWake(line.coming);
  if (!wake) throw new Error("The server tells a run or a dive that is coming, never a rest.");

  const answer = ANSWERS[line.coming];
  return { wake, lean: answer ? toLean(answer, "coming") : null, letGo: line.pull === "Rest" && line.reeling };
}

export function findTwitchTone(result) {
  const tone = TWITCH_TONES[result];
  if (!tone) throw new Error(`A twitch came to "${result}", which the page does not know.`);
  return tone;
}

function findWake(pull) {
  if (!(pull in WAKES)) throw new Error(`The fish pulls "${pull}", which the page does not know.`);
  return WAKES[pull];
}

function toLean(answer, state) {
  return { key: answer.key, side: answer.side, state };
}

function findLeanState(lean, against) {
  if (lean === against) return "done";
  return lean === -against ? "wrong" : "do";
}

// A fish about to bolt is not reeled any more.
function findReel(line, ahead) {
  if (line.pull !== "Rest" || ahead) return null;
  return line.reeling ? "done" : "do";
}
