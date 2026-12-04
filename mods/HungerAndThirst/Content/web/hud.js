// Hunger and Thirst bars. The game loads hud.html in a viewport the size of the bars; index.html shows the same bars
// for the browser preview. In game, ReadyM's CEF bridge supplies window.readym and SustenancePage.cs pushes the whole
// state as one JSON message (HatState) whenever it changes and once a second. The page sends back Ready, and Cursor:
// whether the game shows its mouse cursor (one of its menus is open).
//
// In a normal browser there is no readym, so a small mock plays the game and the server: the meters fall quickly,
// X takes a bite out of both and E is a meal. Add ?low for low meters.

(function () {
  'use strict';

  const MAX = 1000;
  const LOW = 500;       // SustenanceScale.Low
  const CRITICAL = 250;  // SustenanceScale.Critical

  const $ = (id) => document.getElementById(id);
  const hud = $('hud');

  // A drop bigger than this (points) leaves a trail; slow decay just moves the fill.
  const TRAIL_MIN = 8;
  // How long the trail holds before sliding after the fill, in ms.
  const TRAIL_HOLD = 600;

  let cursorEpoch = 0;              // the game's cursorEpoch: a new one means "forget what you reported"
  let forgetCursor = () => {};      // set by watchCursor
  const meters = {};   // per meter: the value last drawn, where the trail is, and its pending timer

  // ---- drawing ----

  function render(state) {
    if (typeof state.cursorEpoch === 'number' && state.cursorEpoch !== cursorEpoch) {
      cursorEpoch = state.cursorEpoch;
      forgetCursor();
    }
    hud.classList.toggle('hidden', !state.ready || !!state.hudHidden);
    meter('satiety', state.satiety);
    meter('hydration', state.hydration);
  }

  // Draws a meter: the fill drains from the right like fatigue. A sudden drop leaves a lighter trail at the old
  // value, which slides after the fill once TRAIL_HOLD has passed. Going up (a meal) moves the trail with it.
  function meter(id, value) {
    const el = $(id);
    const m = meters[id] || (meters[id] = { trail: value, timer: 0 });
    const width = (v) => `${(Math.max(0, Math.min(MAX, v)) / MAX) * 100}%`;

    el.querySelector('.fill').style.width = width(value);
    if (value >= m.trail || m.trail - value < TRAIL_MIN && !m.timer) {
      m.trail = value;
    } else if (!m.timer) {
      m.timer = setTimeout(() => {
        m.timer = 0;
        m.trail = meters[id].value;
        el.querySelector('.trail').style.width = width(m.trail);
      }, TRAIL_HOLD);
    }
    m.value = value;
    el.querySelector('.trail').style.width = width(m.trail);
    el.classList.toggle('low', value < LOW && value >= CRITICAL);
    el.classList.toggle('critical', value < CRITICAL);
  }

  // ---- the game ----

  function gameBridge() {
    const r = window.readym;
    const onState = (a, b) => {
      // HatState carries (seq, json); accept a bare json too.
      const json = typeof b === 'string' ? b : a;
      try {
        render(JSON.parse(json));
      } catch (e) {
        console.error('[HungerAndThirst] bad state message', e);
      }
    };
    try {
      if (typeof r.onHatState === 'function') r.onHatState(onState);
      else r.on('HatState', onState);
    } catch (e) {
      console.error('[HungerAndThirst] could not listen for HatState', e);
    }
    const send = (name, ...args) => {
      try {
        r['send' + name](...args);
      } catch (e) {
        console.warn('[HungerAndThirst] send' + name + ' did not go through', e);
      }
    };
    watchCursor((shown) => send('HatCursor', shown ? 1 : 0, cursorEpoch));
    return { ready: () => send('HatReady') };
  }

  // ---- whether the game shows its mouse cursor ----
  //
  // The game shows it exactly while one of its menus is open (inventory, containers, map, dialogue, pause), and the
  // SDK gives mods no other sign of a menu. Every page gets the cursor each tick while it is shown, through
  // window.__readym_cursor, the SDK's own hit-test hook, and is told once with (-1, -1) when it goes. This wraps that
  // hook, keeps calling the SDK's function, and reports only changes. The SDK may install its function before or
  // after this script runs, so the property is taken over with a setter that keeps whichever it installs. After a load
  // the game sends a new cursorEpoch and this forgets its last report, so the next call reports afresh.
  function watchCursor(report) {
    let inner = window.__readym_cursor;
    let shown = null;
    forgetCursor = () => { shown = null; };
    function wrapper(x, y) {
      const now = !(x === -1 && y === -1);
      if (now !== shown) {
        shown = now;
        report(now);
      }
      if (typeof inner === 'function') return inner.apply(this, arguments);
      return undefined;
    }
    try {
      Object.defineProperty(window, '__readym_cursor', {
        configurable: true,
        get: () => wrapper,
        set: (fn) => { inner = fn; },
      });
    } catch (e) {
      console.warn('[HungerAndThirst] could not watch the cursor; the bars stay up in menus', e);
    }
  }

  // ---- the browser preview ----

  function mockBridge() {
    const params = new URLSearchParams(location.search);
    const s = {
      ready: true,
      satiety: params.has('low') ? 140 : 720,
      hydration: params.has('low') ? 60 : 430,
      satietyRate: 5.6,
      hydrationRate: 8.3,
    };
    const push = () => render({ ...s });
    setInterval(() => {
      // Sped up 60x so the bars visibly move in the preview.
      s.satiety = Math.max(0, s.satiety - s.satietyRate);
      s.hydration = Math.max(0, s.hydration - s.hydrationRate);
      push();
    }, 1000);
    document.addEventListener('keydown', (e) => {
      const key = e.key.toLowerCase();
      if (key === 'x') {
        s.satiety = Math.max(0, s.satiety - 150);
        s.hydration = Math.max(0, s.hydration - 150);
      } else if (key === 'e') {
        s.satiety = Math.min(MAX, s.satiety + 200);
        s.hydration = Math.min(MAX, s.hydration + 200);
      } else {
        return;
      }
      push();
    });
    const note = document.createElement('div');
    note.className = 'preview-note';
    note.textContent = 'Browser preview. X takes a bite out of both bars to show the trail, E is a meal. '
      + 'Meters fall 60x faster.';
    document.body.append(note);
    document.body.style.background = 'linear-gradient(160deg, #4a5a3a, #23301f 60%, #1a1a14)';
    return { ready: () => push() };
  }

  const bridge = typeof window.readym === 'object' && window.readym !== null ? gameBridge() : mockBridge();
  bridge.ready();
})();
