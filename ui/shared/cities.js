// The cities a merchant guild is chartered in, as the server names them (MerchantCity.cs, tied by a test), and the key
// of each in the permit texts.
export const MERCHANT_CITIES = ["ImperialCity", "Anvil", "Bravil", "Bruma", "Cheydinhal", "Chorrol", "Leyawiin", "Skingrad"];

export const cityKey = (city) => city.replace(/(?<=[a-z])(?=[A-Z])/g, "_").toLowerCase();
