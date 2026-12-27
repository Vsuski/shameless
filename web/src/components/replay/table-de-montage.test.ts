import { espacer } from "@/components/replay/table-de-montage";

it("écarte les repères trop serrés sans les sortir de la ligne", () => {
  expect(espacer([10, 12, 50, 99], 20, 100)).toEqual([10, 30, 50, 90]);
  expect(espacer([95, 97, 99], 20, 100)).toEqual([50, 70, 90]);
  expect(espacer([], Infinity, 100)).toEqual([]);
});
