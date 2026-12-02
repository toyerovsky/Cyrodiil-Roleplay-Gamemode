import { HISTORY } from "../gambling/pretend.js";
import admin from "../../locales/en/admin.json";
import factionTexts from "../../locales/en/faction.json";
import noticeTexts from "../../locales/en/notices.json";
import permitTexts from "../../locales/en/permit.json";
import sanctionTexts from "../../locales/en/sanctions.json";
import spawnTexts from "../../locales/en/spawn.json";
import staff from "../../locales/en/staff.json";
import buildingTexts from "../../locales/en/building.json";
import { cityKey } from "../shared/cities.js";
import { CATEGORIES } from "../shared/factions.js";
import { fill } from "../shared/locale.js";

const ANSWER_MS = 50;
const MINUTE_MS = 60_000;
const DAY_MS = 24 * 60 * MINUTE_MS;
const AUDIT_PAGE = 25;
const AUDIT_ENTRIES = 40;
const ROLL_PAGE = 25;
const ROLL_COUNT = 34;
const ROLLERS = ["Marius Varro", "Lucia Gallus", "Brannoc", "Elsia Ramaryn"];
const ROLL_AREAS = ["L_ICMarketDistrict", "L_Tamriel", "L_PersistentDungeon-2C171"];
const SPAWN = { x: 25610, y: -91240, z: 1215 };
const SPAWN_HERE = { x: 26002, y: -90418, z: 1198 };
const ALL_COMMANDS = [
  "duty", "aheal", "afeed", "ahp", "arevive", "agoto", "abring", "aback", "atp", "afreeze", "aunfreeze", "amute", "aunmute", "awarn", "akick",
  "aban", "aunban", "agold", "aitem", "aroles", "atime", "aweather", "aspawn", "amsg", "alore", "afaction",
  "anotice", "aspec", "acap", "astat", "agamble", "aplot",
];
const ADMIN_COMMANDS = ["agold", "aitem", "aroles", "atime", "aweather", "aban", "aunban", "aspawn", "afaction", "aspec", "acap", "astat"];

// A Knight's caps: what it masters to 100 (no cap), trained 60 or 75, the rest 30 or 50; values as a mid-game knight.
const STAT_ROWS = [
  ["Strength", "Strength", 62, null], ["Intelligence", "Intelligence", 34, 50], ["Willpower", "Willpower", 41, 75], ["Agility", "Agility", 45, 50],
  ["Speed", "Speed", 48, null], ["Endurance", "Endurance", 58, null], ["Personality", "Personality", 39, 75], ["Luck", "Luck", 50, 50],
  ["Armorer", "Armorer", 44, null], ["Athletics", "Athletics", 51, 60], ["Blade", "Blade", 67, null], ["Block", "Block", 55, null],
  ["Blunt", "Blunt", 38, null], ["HandToHand", "Hand to Hand", 25, 60], ["HeavyArmor", "Heavy Armor", 61, null], ["Alchemy", "Alchemy", 12, 30],
  ["Alteration", "Alteration", 9, 30], ["Conjuration", "Conjuration", 7, 30], ["Destruction", "Destruction", 30, 30], ["Illusion", "Illusion", 11, 30],
  ["Mysticism", "Mysticism", 8, 30], ["Restoration", "Restoration", 36, 60], ["Acrobatics", "Acrobatics", 22, 30], ["LightArmor", "Light Armor", 15, 30],
  ["Marksman", "Marksman", 19, 30], ["Mercantile", "Mercantile", 24, 30], ["Security", "Security", 10, 30], ["Sneak", "Sneak", 13, 30],
  ["Speechcraft", "Speechcraft", 33, 60],
];
const STATS = STAT_ROWS.map(([id, name, value, cap]) => ({ id, name, value, cap, overridden: false }));
const SELF = 1;
const MODERATOR_COMMANDS = ALL_COMMANDS.filter((command) => !ADMIN_COMMANDS.includes(command));

// A player with a character, outside, healthy and free, unless the changes say otherwise.
const makePlayer = (number, name, nickname, changes = {}) => ({
  number, name, nickname, roles: [], character: true, muted: false, frozen: false, area: "L_Tamriel", health: 80, healthMax: 80,
  ...changes,
});
const AWAY = { area: null, health: null, healthMax: null };
const CROWD = ["Aelia Sabina", "Glarthir", "Hrodulf the Bold", "Elsia Ramaryn", "Valus Odiil", "Sinderion", "Ra'jhan", "Martin Septim"];

const PLAYERS = [
  makePlayer(1, "Marcus Varro", "Toyer", { roles: ["owner"], health: 120, healthMax: 120 }),
  makePlayer(3, "Lucia Gallus", "lucia_g", { muted: true, health: 64, healthMax: 90 }),
  makePlayer(4, "Brannoc the Unlucky Wanderer of the Gold Coast", "brannoc1987_long_nickname", {
    frozen: true,
    area: "L_PersistentDungeon-1A2B3",
    health: 0,
    healthMax: 140,
  }),
  makePlayer(7, "J'zargo", "jz", { roles: ["moderator"], ...AWAY }),
  makePlayer(9, "[9]", "newcomer", { character: false, ...AWAY }),
  ...CROWD.map((name, index) => makePlayer(10 + index, name, `player${10 + index}`)),
];

const PLACES = [
  ["anvil-north-gate", "Anvil, north gate", "gate"], ["bravil", "Bravil", "gate"], ["bruma-east-gate", "Bruma, east gate", "gate"],
  ["bruma-north-gate", "Bruma, north gate", "gate"], ["chorrol-north-gate", "Chorrol, north gate", "gate"],
  ["imperial-city", "Imperial City", "gate"], ["kvatch", "Kvatch", "gate"], ["leyawiin-east-gate", "Leyawiin, east gate", "gate"],
  ["skingrad-west-gate", "Skingrad, west gate", "gate"],
  ["anvil-lighthouse", "Anvil Lighthouse", "city"], ["imperial-city-waterfront", "Imperial City Waterfront", "city"],
  ["weye", "Weye", "settlement"], ["pells-gate", "Pell's Gate", "settlement"], ["aleswell", "Aleswell", "settlement"],
  ["hackdirt", "Hackdirt", "settlement"], ["cropsford", "Cropsford", "settlement"], ["harluns-watch", "Harlun's Watch", "settlement"],
  ["roxey-inn", "Roxey Inn", "inn"], ["the-drunken-dragon-inn", "The Drunken Dragon Inn", "inn"], ["wawnet-inn", "Wawnet Inn", "inn"],
].map(([id, name, kind]) => ({ id, name, kind }));

const ITEMS = [
  ["WeapIronLongsword", "Iron Longsword", "WEAP"], ["ArenaIronLongsword", "Iron Longsword", "WEAP"],
  ["WeapSteelLongsword", "Steel Longsword", "WEAP"], ["WeapElvenLongsword", "Elven Longsword", "WEAP"],
  ["WeapIronDagger", "Iron Dagger", "WEAP"], ["WeapSteelWarAxe", "Steel War Axe", "WEAP"], ["WeapIronBow", "Iron Bow", "WEAP"],
  ["ArmorIronCuirass", "Iron Cuirass", "ARMO"], ["ArmorLeatherBoots", "Leather Boots", "ARMO"],
  ["ClothesShirt01", "Coarse Linen Shirt", "CLOT"], ["Lockpick", "Lockpick", "MISC"], ["Torch02", "Torch", "LIGH"],
  ["Breadloaf", "Bread Loaf", "INGR"], ["PotionRestoreHealthS", "Potion of Healing", "ALCH"],
  ["Arrow1Iron", "Iron Arrow", "AMMO"], ["SoulGem5GrandEmpty", "Grand Soul Gem", "SLGM"],
].map(([id, name, type]) => ({ id, name, type, count: 0, worn: false }));
const SEARCH_FROM = 2;

// The plots the staff look after: one a player owns, building with a friend and sharing with their faction, one for
// sale, and one kept off sale for an event, built on by two builders. /aplot changes them as the server would.
function pretendPlots() {
  let all = [
    { id: 3, area: "L_Tamriel", tileX: 140, tileY: -775, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100,
      owner: 21, ownerName: "Marius Varro", forSale: true, pieces: 64, builders: [{ character: 41, name: "Lucia Gallus" }], sharedWithFaction: true },
    { id: 4, area: "L_Tamriel", tileX: 158, tileY: -775, kind: "Residential", width: 10, depth: 10, heightMetres: 15, price: 4000, weeklyTax: 80,
      owner: null, ownerName: null, forSale: true, pieces: 0, builders: [], sharedWithFaction: false },
    { id: 5, area: "L_Tamriel", tileX: 120, tileY: -760, kind: "Industrial", width: 24, depth: 16, heightMetres: 25, price: 0, weeklyTax: 0,
      owner: null, ownerName: null, forSale: false, pieces: 12, builders: [{ character: 52, name: "Elsia Ramaryn" }, { character: 53, name: "Brannoc" }],
      sharedWithFaction: false },
  ];
  const say = (key, values) => fill(buildingTexts[`building.${key}`], values);
  const change = (id, values) => (all = all.map((plot) => (plot.id === id ? { ...plot, ...values } : plot)));
  return {
    list: () => all,
    run(line) {
      const [, verb, mark, ...rest] = line.split(" ");
      const id = Number(mark.slice(1));
      const plot = all.find((each) => each.id === id);
      if (verb === "go") return say("staff_at_plot", { plot: id });
      if (verb === "remove") {
        all = all.filter((each) => each.id !== id);
        return `Plot #${id} is gone with everything on it.`;
      }
      if (verb === "owner" && rest[0] === "none") {
        change(id, { owner: null, ownerName: null, sharedWithFaction: false });
        return say("staff_owner_none", { plot: id });
      }
      if (verb === "owner") {
        const name = rest.join(" ");
        change(id, { owner: 60, ownerName: name, sharedWithFaction: false });
        return say("staff_owner_set", { plot: id, name });
      }
      if (verb === "sale") {
        change(id, { forSale: rest[0] === "on" });
        return say(rest[0] === "on" ? "staff_for_sale" : "staff_not_for_sale", { plot: id });
      }
      if (verb === "terms") change(id, { price: Number(rest[0]), weeklyTax: Number(rest[1]) });
      if (verb === "height") change(id, { heightMetres: Number(rest[0]) });
      if (verb === "kind") change(id, { kind: rest[0] === "industrial" ? "Industrial" : "Residential" });
      if (["terms", "height", "kind"].includes(verb)) {
        const now = all.find((each) => each.id === id);
        return say("staff_terms", { plot: id, kind: now.kind, price: now.price, tax: now.weeklyTax, metres: now.heightMetres });
      }
      if (verb === "builder" && rest[0] === "add") {
        const name = rest.slice(1).join(" ");
        change(id, { builders: [...plot.builders, { character: 70 + plot.builders.length, name }] });
        return say("staff_builder_added", { name, plot: id });
      }
      if (verb === "builder") {
        const gone = plot.builders.find((builder) => `#${builder.character}` === rest[1]);
        change(id, { builders: plot.builders.filter((builder) => builder !== gone) });
        return say("staff_builder_removed", { name: gone?.name ?? "", plot: id });
      }
      change(id, { sharedWithFaction: rest[0] === "on" });
      return say(rest[0] === "on" ? "staff_shared_on" : "staff_shared_off", { plot: id });
    },
  };
}

// The factions the staff read: the Fighters Guild with its ranks and a long roll, the Mages Guild, and one whose only
// member is its leader. /afaction changes them as the server would.
function pretendFactions(now) {
  const member = (id, name, rank, online, daysAway = 0) => ({
    id, name, rank, leader: rank === 1, online, lastSeenAt: now - daysAway * DAY_MS,
  });
  const ranks = () => [
    { number: 1, name: "Master", kind: "Leader", permissions: [] },
    { number: 3, name: "Champion", kind: "Custom", permissions: ["Invite", "Kick", "Ranks"] },
    { number: 4, name: "Warder", kind: "Custom", permissions: ["Invite"] },
    { number: 2, name: "Associate", kind: "Entry", permissions: [] },
  ];
  let all = [
    {
      id: 7, name: "Fighters Guild", foundedAt: now - 21 * DAY_MS, category: "Merchants", merchantCity: "Chorrol", ranks: ranks(),
      members: [
        member(1, "Marcus Varro", 1, 1), member(2, "Modryn Oreyn", 3, null, 1), member(3, "Burz gro-Khash", 4, null, 2),
        member(4, "Brannoc the Unlucky Wanderer of the Gold Coast", 4, 4), member(5, "Lum gro-Baroth", 2, null, 1),
        ...CROWD.map((name, index) => member(6 + index, name, 2, index % 3 === 0 ? 10 + index : null, index)),
      ],
    },
    {
      id: 9, name: "Mages Guild of the Arcane University", foundedAt: now - 12 * DAY_MS, category: "Wizards", merchantCity: "None", ranks: ranks().filter((rank) => rank.kind !== "Custom"),
      members: [member(21, "Raminus Polus", 1, null, 3), member(22, "Lucia Gallus", 2, 3)],
    },
    {
      id: 12, name: "Thieves", foundedAt: now - 2 * DAY_MS, category: "Society", merchantCity: "None", ranks: ranks().filter((rank) => rank.kind !== "Custom"),
      members: [member(31, "J'zargo", 1, 7)],
    },
  ];
  const find = (id) => all.find((faction) => faction.id === id);
  const say = (key, args) => fill(factionTexts[`faction.staff.${key}`], args);
  return {
    list: () =>
      all.map((faction) => ({
        id: faction.id,
        name: faction.name,
        members: faction.members.length,
        online: faction.members.filter((each) => each.online !== null).length,
        leaders: faction.members.filter((each) => each.leader).map((each) => each.name),
        foundedAt: faction.foundedAt,
        category: faction.category,
      })),
    read(id) {
      const faction = find(id);
      if (!faction) return { id, card: null };
      const count = (rank) => faction.members.filter((each) => each.rank === rank.number).length;
      return { id, card: { ...faction, ranks: faction.ranks.map((rank) => ({ ...rank, members: count(rank) })) } };
    },
    run(line) {
      const [, verb, mark, ...rest] = line.split(" ");
      const faction = find(Number(mark.slice(1)));
      const chosen = faction.members.find((each) => `#${each.id}` === rest[0]);
      if (verb === "dissolve") all = all.filter((each) => each !== faction);
      if (verb === "dissolve") return say("dissolved", { name: faction.name });
      if (verb === "rename") {
        const old = faction.name;
        faction.name = rest.join(" ");
        return say("renamed", { old, name: faction.name });
      }
      if (verb === "category") {
        faction.category = CATEGORIES.find((each) => each.toLowerCase() === rest[0]);
        return say("category_set", { faction: faction.name, kind: factionTexts[`faction.category.${rest[0]}`] });
      }
      if (verb === "charter") {
        if (rest[0].toLowerCase() === "none") {
          faction.merchantCity = "None";
          return say("unchartered", { faction: faction.name });
        }
        faction.merchantCity = rest[0];
        return say("chartered", { faction: faction.name, city: permitTexts[`permit.city.${cityKey(rest[0])}`] });
      }
      if (verb === "lead") {
        chosen.rank = 1;
        chosen.leader = true;
        return say("lead", { name: chosen.name, faction: faction.name });
      }
      faction.members = faction.members.filter((each) => each !== chosen);
      return say("removed", { name: chosen.name, faction: faction.name });
    },
  };
}

// Brannoc's freeze, on his card and among the sanctions.
const FROZEN = {
  kind: "admin.freeze", nickname: "brannoc1987_long_nickname", character: "Brannoc the Unlucky Wanderer of the Gold Coast",
  until: null, reason: "Running from the guards mid scene", online: 4,
};

// Brannoc's lore card as the staff read it, every field whoever may see it. The others have none.
const LORE = [
  ["title", "identity", "Title", "the Unlucky"],
  ["seenAs", "identity", "Seen as", "a ragged Breton with a limp and a stolen guard's helmet"],
  ["race", "heritage", "Race", "Breton"],
  ["homeland", "heritage", "Homeland", "High Rock"],
  ["occupation", "heritage", "Former trade", "Fishmonger"],
  ["glance", "look", "At a glance", "Smells of the docks. Will not stop talking about his cousin in Daggerfall."],
  ["history", "story", "History", "Lost a boat, a wife and a bet in the same week.\nCame to Cyrodiil to start again, and lost again."],
  ["notes", "story", "Notes", "Owes Glarthir 300 gold. Do not tell anyone."],
  ["currently", "status", "Currently", "Hiding from the guards in a dungeon."],
].map(([id, part, label, text]) => ({ id, part, label, text, long: text.includes("\n") || text.length > 60 }));

const INVENTORY = [
  { id: "0001A2B3", name: "0001A2B3", type: "", count: 1, worn: false },
  { id: "ClothesShirt01", name: "Coarse Linen Shirt", type: "CLOT", count: 1, worn: true },
  { id: "ClothesPants01", name: "Coarse Linens", type: "CLOT", count: 1, worn: true },
  { id: "Gold001", name: "Gold", type: "MISC", count: 1240, worn: false },
  { id: "Lockpick", name: "Lockpick", type: "MISC", count: 12, worn: false },
  { id: "Torch02", name: "Torch", type: "LIGH", count: 2, worn: false },
];

// The owner on duty with every tab, and the players online. #card opens on Brannoc, frozen in a dungeon with a long name.
// #offduty is a moderator off duty: the buttons wait for the duty. #sanctions, #audit, #world and #items open on their
// tab, #dice on the roll log, #factions on the factions, #plots on the plots. The staff member stands outside, where the trader is.
export function pretendGame(readym) {
  const scenario = location.hash.slice(1);
  const now = Date.now();
  const moderator = scenario === "offduty";
  let onDuty = !moderator;
  // #nospawn: none set yet, until Set it where I stand.
  let spawn = scenario === "nospawn" ? null : SPAWN;
  let lore = LORE;
  const emitLater = (name, ...args) => setTimeout(() => readym.emit(name, ...args), ANSWER_MS);
  const guilds = pretendFactions(now);
  const lots = pretendPlots();

  const state = (focus = null) => ({
    tab: ["sanctions", "audit", "world", "items", "dice", "gambling", "factions", "plots"].includes(scenario) ? scenario : scenario === "nospawn" ? "world" : "players",
    focus,
    self: SELF,
    area: "L_Tamriel",
    acting: onDuty,
    onDuty,
    tabs: moderator
      ? ["players", "sanctions", "audit", "world", "dice", "gambling", "factions"]
      : ["players", "items", "sanctions", "audit", "world", "dice", "gambling", "factions", "plots"],
    allowed: moderator ? MODERATOR_COMMANDS : ALL_COMMANDS,
    players: PLAYERS,
    places: PLACES,
    weathers: ["clear", "cloudy", "overcast", "fog", "rain", "thunderstorm", "snow"],
    traders: [
      { id: 1, shop: "general", area: "L_Tamriel", x: 25444, y: -91022, z: 1210 },
      { id: 2, shop: "general", area: "L_ICMarketDistrict", x: 1220, y: 840, z: 96 },
    ],
    spawn,
  });

  const actions = ["admin.heal", "admin.mute", "admin.teleport", "staff.message", "admin.freeze"];
  const details = {
    "admin.mute": "minutes=30, reason=Shouting over the wedding at the chapel, again and again",
    "admin.teleport": "to=weye",
  };
  // Newest first: a d20 now and then, two d6, and a lore card's trait rolled with five d20.
  const games = Array.from({ length: 55 }, (_, index) => ({ ...HISTORY[index % HISTORY.length], id: 100 - index }));
  const rolls = Array.from({ length: ROLL_COUNT }, (_, index) => {
    const dice =
      index % 5 === 2
        ? [6, 1, 17, 11, 15].map((value) => ({ sides: 20, value }))
        : index % 3 === 1
          ? [{ sides: 6, value: 1 + (index % 6) }, { sides: 6, value: 6 - (index % 6) }]
          : [{ sides: 20, value: 1 + ((index * 7) % 20) }];
    return {
      id: ROLL_COUNT - index,
      at: now - index * 11 * MINUTE_MS,
      character: ROLLERS[index % ROLLERS.length],
      asked: "",
      dice,
      total: dice.reduce((sum, die) => sum + die.value, 0),
      reason: index % 5 === 2 ? "Lazy" : null,
      area: ROLL_AREAS[index % ROLL_AREAS.length],
    };
  });

  const entries = Array.from({ length: AUDIT_ENTRIES }, (_, index) => ({
    id: 1000 - index,
    at: now - index * 37 * MINUTE_MS,
    action: actions[index % actions.length],
    actor: "Marcus Varro (Toyer)",
    target: index % 4 === 3 ? null : "Brannoc the Unlucky Wanderer of the Gold Coast (brannoc1987_long_nickname)",
    details: details[actions[index % actions.length]] ?? null,
  }));

  const card = (number) => {
    const player = PLAYERS.find((each) => each.number === number);
    return {
      number,
      name: player.name,
      nickname: player.nickname,
      account: "3f2b9d4e-8a1c-4c6e-9b7a-1d2e3f4a5b6c",
      accountCreatedAt: now - 41 * DAY_MS,
      previousVisitAt: now - DAY_MS,
      characterCreatedAt: player.character ? now - 3 * DAY_MS : null,
      playedSeconds: 26_712,
      specialization: specializationId,
      specializationId,
      stats: player.area ? stats : stats.map((stat) => ({ ...stat, value: null })),
      area: player.area,
      position: player.area ? "25444 -91022 1210" : null,
      sanctions: player.frozen ? [{ ...FROZEN, account: "3f2b9d4e", by: "Marcus Varro (Toyer)", since: now - 9 * MINUTE_MS }] : [],
      history: entries.slice(0, 6),
      inventory: player.area ? INVENTORY : null,
    };
  };

  const sanctions = [
    {
      kind: "ban", account: "a1b2c3d4-0000-4000-8000-000000000001", nickname: "griefer42", character: "Nobody Special",
      since: null, until: null, reason: "Killing new players at the gate, three times", by: null, online: null,
    },
    {
      kind: "admin.mute", account: "a1b2c3d4-0000-4000-8000-000000000003", nickname: "lucia_g", character: "Lucia Gallus",
      since: now - 5 * MINUTE_MS, until: now + 25 * MINUTE_MS, reason: "Shouting over a wedding", by: "Marcus Varro (Toyer)", online: 3,
    },
    { ...FROZEN, account: "a1b2c3d4-0000-4000-8000-000000000004", by: "J'zargo (jz)", since: now - 9 * MINUTE_MS },
  ];

  // Three notices up, one of them as long as a notice may be and one of several lines.
  let notices = [
    { id: 31, board: 3, area: "L_ICMarketDistrict", author: "Lucia Gallus", posted: now - 25 * MINUTE_MS, until: now + 7 * DAY_MS - 25 * MINUTE_MS,
      text: "Lost: a silver ring with a blue stone, somewhere between the Market District and the Arena.\nA reward for its return." },
    { id: 30, board: 3, area: "L_ICMarketDistrict", author: "Brannoc the Unlucky Wanderer of the Gold Coast", posted: now - 3 * DAY_MS, until: now + 4 * DAY_MS,
      text: "Wanted: a steady hand with a bow for the caravan to Bravil, leaving the Imperial City at dawn three days from now. Fair pay in gold and a share of what we sell on the way. Ask at the Merchants Inn for Jeanne, and bring your own arrows, we are not a charity." },
    { id: 22, board: 1, area: "L_Tamriel", author: "Elsia Ramaryn", posted: now - 6 * DAY_MS, until: now + DAY_MS, text: "Selling a horse. Weye, by the stables." },
  ];

  const answers = {
    duty: () => (onDuty ? staff["staff.duty_on"] : fill(staff["staff.duty_off"].other, { count: 42 })),
    aheal: (name) => fill(admin["admin.healed"], { name }),
    afeed: (name) => fill(admin["admin.fed"], { name }),
    afreeze: (name) => fill(sanctionTexts["sanctions.frozen"], { name }),
    awarn: (name) => fill(sanctionTexts["sanctions.warned"], { name }),
    atp: (place) => fill(admin["admin.teleported_to"], { place }),
    aspawn: (what) => (what === "go" ? spawnTexts["spawn.went"] : spawnTexts["spawn.set"]),
  };

  let specializationId = "Knight";
  let stats = STATS.map((stat) => ({ ...stat }));
  const setStat = (id, change) => (stats = stats.map((stat) => (stat.id === id ? { ...stat, ...change } : stat)));

  readym.onSend((name, args) => {
    if (name === "AdminReady") emitLater("State", JSON.stringify(state(scenario === "card" ? 4 : null)));
    if (name === "AdminAsk") {
      const [kind, argument] = args;
      if (kind === "card") emitLater("Part", kind, JSON.stringify(card(Number(argument))));
      if (kind === "sanctions") emitLater("Part", kind, JSON.stringify(sanctions));
      if (kind === "notices") emitLater("Part", kind, JSON.stringify(notices));
      if (kind === "factions") emitLater("Part", kind, JSON.stringify(guilds.list()));
      if (kind === "plots") emitLater("Part", kind, JSON.stringify(lots.list()));
      if (kind === "faction") emitLater("Part", kind, JSON.stringify(guilds.read(Number(argument))));
      if (kind === "lore") {
        const number = Number(argument);
        const name = PLAYERS.find((player) => player.number === number)?.name ?? "";
        emitLater("Part", kind, JSON.stringify({ number, name, namePublic: false, view: { header: name, level: "staff", fields: number === 4 ? lore : [] } }));
      }
      if (kind === "items") {
        const { text, type } = JSON.parse(argument);
        const wanted = text.toLowerCase();
        const found = ITEMS.filter(
          (item) => (!type || item.type === type) && (wanted.length < SEARCH_FROM || `${item.id} ${item.name}`.toLowerCase().includes(wanted)),
        );
        emitLater("Part", kind, JSON.stringify(found.sort((a, b) => a.name.localeCompare(b.name))));
      }
      if (kind === "gambling") {
        const { player, before } = JSON.parse(argument);
        const matching = games.filter((game) => (!before || game.id < before) && `${game.first} ${game.second}`.toLowerCase().includes((player ?? "").toLowerCase()));
        emitLater("Part", kind, JSON.stringify({ games: matching.slice(0, 50), more: matching.length > 50 }));
      }
      if (kind === "rolls") {
        const { player, before } = JSON.parse(argument);
        const wanted = (player ?? "").toLowerCase();
        const matching = rolls.filter((roll) => roll.character.toLowerCase().includes(wanted));
        const from = before ? matching.findIndex((roll) => roll.id < before) : 0;
        const page = matching.slice(from, from + ROLL_PAGE);
        emitLater("Part", kind, JSON.stringify({ rolls: page, more: from + ROLL_PAGE < matching.length, appended: !!before }));
      }
      if (kind === "audit") {
        const { before } = JSON.parse(argument);
        const from = before ? entries.findIndex((entry) => entry.id < before) : 0;
        const page = entries.slice(from, from + AUDIT_PAGE);
        emitLater("Part", kind, JSON.stringify({ entries: page, more: from + AUDIT_PAGE < entries.length, appended: !!before }));
      }
    }
    if (name === "AdminRun") {
      const [line] = args;
      const [command, , ...rest] = line.slice(1).split(" ");
      if (command === "agamble") { const game = games.find((game) => game.id === Number(line.split(" ")[2])); if (game) game.status = "Cancelled"; }
      if (command === "duty") onDuty = !onDuty;
      if (line === "/aspawn here") spawn = SPAWN_HERE;
      if (command === "alore") lore = lore.filter((field) => field.id !== line.split(" ")[3]);
      if (command === "aspec") specializationId = rest[0] === "none" ? null : rest[0];
      if (command === "acap") setStat(rest[0], rest[1] === "clear" ? { cap: STATS.find((stat) => stat.id === rest[0]).cap, overridden: false } : { cap: Number(rest[1]), overridden: true });
      if (command === "astat") setStat(rest[0], { value: Number(rest[1]) });
      if (command === "anotice") {
        const id = Number(line.split(" ")[2]);
        notices = notices.filter((notice) => notice.id !== id);
        emitLater("Answer", fill(noticeTexts["notices.notice_removed"], { id }), true);
        return;
      }
      const who = PLAYERS.find((player) => line.split(" ")[1] === String(player.number))?.name ?? rest.join(" ");
      const text =
        command === "afaction"
          ? guilds.run(line)
          : command === "aplot"
          ? lots.run(line)
          : (answers[command]?.(["atp", "aspawn"].includes(command) ? line.split(" ")[1] : who) ?? `${line}: done`);
      emitLater("Answer", text, true);
      emitLater("State", JSON.stringify(state()));
    }
  });
}
