import { COST_TIERS, costTier, groupByCostTier, gainText, bonusText, points, tierSuivant } from "./cost";

describe("points", () => {
  it("shows a cost in points, to the hundredth like everywhere else", () => {
    expect(points(3)).toBe("3,00 pts");
    expect(points(2.5)).toBe("2,50 pts");
    expect(points(1.45)).toBe("1,45 pts");
    expect(points(1.3333)).toBe("1,33 pts");
  });
});

describe("costTier", () => {
  it("maps each cost from 1 to 6 to its tier", () => {
    expect([1, 2, 3, 4, 5, 6].map(costTier)).toEqual(["D", "C", "B", "A", "S", "SS"]);
  });

  it("rounds a fractional cost set by an admin", () => {
    expect(costTier(3.4)).toBe("B");
    expect(costTier(4.5)).toBe("S");
  });

  it("starts each tier at x.45, so 2.45 is in B", () => {
    expect(costTier(2.44)).toBe("C");
    expect(costTier(2.45)).toBe("B");
    expect(costTier(1.45)).toBe("C");
  });

  it("puts a player without cost yet in D", () => {
    expect(costTier(0)).toBe("D");
  });

  it("lists the tiers from the highest", () => {
    expect(COST_TIERS).toEqual(["SS", "S", "A", "B", "C", "D"]);
  });
});

describe("tierSuivant", () => {
  it("says what is missing to reach the tier above, to the hundredth", () => {
    expect(tierSuivant(4.75)).toEqual({ tier: "SS", manque: "0,70 pt" });
    expect(tierSuivant(4.44)).toEqual({ tier: "S", manque: "0,01 pt" });
    expect(tierSuivant(4.45)).toEqual({ tier: "SS", manque: "1,00 pt" });
    expect(tierSuivant(1)).toEqual({ tier: "C", manque: "0,45 pt" });
  });

  it("has nothing above SS", () => {
    expect(tierSuivant(5.45)).toBeNull();
  });

  it("lands exactly on the next tier once the missing points are won, for every cost", () => {
    for (let c = 100; c < 545; c++) {
      const { tier, manque } = tierSuivant(c / 100)!;
      const atteint = c + Math.round(parseFloat(manque.replace(",", ".")) * 100);
      expect(costTier(atteint / 100)).toBe(tier);
      expect(costTier((atteint - 1) / 100)).toBe(costTier(c / 100));
    }
  });
});

describe("groupByCostTier", () => {
  it("keeps the non-empty tiers from SS down, highest cost first within a tier", () => {
    const players = [
      { prenom: "Alice", currentCost: 3 },
      { prenom: "Bob", currentCost: 6 },
      { prenom: "Chloé", currentCost: 3.4 },
      { prenom: "Anna", currentCost: 3 },
    ];

    expect(groupByCostTier(players)).toEqual([
      { tier: "SS", players: [{ prenom: "Bob", currentCost: 6 }] },
      {
        tier: "B",
        players: [
          { prenom: "Chloé", currentCost: 3.4 },
          { prenom: "Alice", currentCost: 3 },
          { prenom: "Anna", currentCost: 3 },
        ],
      },
    ]);
  });
});

describe("gainText", () => {
  it.each([
    [0.23, "+0,23 pt"],
    [-0.05, "−0,05 pt"],
    [0, "0 pt"],
  ])("écrit %s au centième", (gain, texte) => {
    expect(gainText(gain)).toBe(texte);
  });
});

describe("bonusText", () => {
  it.each([
    [1, null],
    [1.25, "×1,25"],
    [1.5, "×1,5"],
  ])("écrit le multiplicateur %s", (multiplicateur, texte) => {
    expect(bonusText({ multiplicateur })).toBe(texte);
  });
});
