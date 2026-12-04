// @vitest-environment node
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import {
  BANK_MOST_AT_ONCE,
  CHAT_HISTORY_LINES,
  CHAT_MAX_LENGTH,
  FACTION_NAME_MAX,
  FACTION_NAME_MIN,
  FACTION_RANK_NAME_MAX,
  FACTION_RANK_NAME_MIN,
  MAX_MINUTES,
  MOST_ITEM_PIECES,
  NAME_MAX_LENGTH,
  NAME_MIN_LENGTH,
  PLOT_MOST_GOLD,
  PLOT_MOST_HEIGHT_METRES,
  PROP_SEARCH_MOST_LENGTH,
  REASON_MIN_LENGTH,
  WHEEL_PAGE_SIZE,
} from "../shared/limits.js";

const SRC = fileURLToPath(new URL("../../src/", import.meta.url));

function readConstant(file, name) {
  const match = readFileSync(SRC + file, "utf8").match(new RegExp(`const int ${name} = ([\\d_]+);`));
  if (!match) throw new Error(`${name} is not in ${file}`);
  return Number(match[1].replaceAll("_", ""));
}

describe("a page's limits", () => {
  it("are the server's", () => {
    expect(CHAT_MAX_LENGTH).toBe(readConstant("CyrodiilRP.Common/Chat/ChatLimits.cs", "MaxMessageLength"));
    expect(CHAT_HISTORY_LINES).toBe(readConstant("CyrodiilRP.Common/Chat/ChatLimits.cs", "HistoryLines"));
    expect(NAME_MIN_LENGTH).toBe(readConstant("CyrodiilRP.Server/Characters/NameRules.cs", "MinLength"));
    expect(NAME_MAX_LENGTH).toBe(readConstant("CyrodiilRP.Server/Characters/NameRules.cs", "MaxLength"));
    expect(REASON_MIN_LENGTH).toBe(readConstant("CyrodiilRP.Server/Commands/CommandCall.cs", "MinReasonLength"));
    expect(MAX_MINUTES).toBe(readConstant("CyrodiilRP.Server/Commands/CommandLine.cs", "MaxMinutes"));
    expect(WHEEL_PAGE_SIZE).toBe(readConstant("CyrodiilRP.Server/Interactions/WheelOptions.cs", "PageSize"));
    expect(MOST_ITEM_PIECES).toBe(readConstant("CyrodiilRP.Server/Admin/ItemCommands.cs", "MostPieces"));
    expect(FACTION_NAME_MIN).toBe(readConstant("CyrodiilRP.Server/Faction/FactionRules.cs", "MinNameLength"));
    expect(FACTION_NAME_MAX).toBe(readConstant("CyrodiilRP.Server/Faction/FactionRules.cs", "MaxNameLength"));
    expect(FACTION_RANK_NAME_MIN).toBe(readConstant("CyrodiilRP.Server/Faction/FactionRules.cs", "MinRankNameLength"));
    expect(FACTION_RANK_NAME_MAX).toBe(readConstant("CyrodiilRP.Server/Faction/FactionRules.cs", "MaxRankNameLength"));
    expect(BANK_MOST_AT_ONCE).toBe(readConstant("CyrodiilRP.Server/Bank/BankRules.cs", "MostAtOnce"));
    expect(PROP_SEARCH_MOST_LENGTH).toBe(readConstant("CyrodiilRP.Server/Building/PropIndex.cs", "MostTextLength"));
    expect(PLOT_MOST_GOLD).toBe(readConstant("CyrodiilRP.Server/Building/ArchitectRules.cs", "MostGold"));
    expect(PLOT_MOST_HEIGHT_METRES).toBe(readConstant("CyrodiilRP.Server/Building/ArchitectRules.cs", "MostHeightMetres"));
  });
});
