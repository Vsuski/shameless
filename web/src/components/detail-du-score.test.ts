import { expect, it } from "vitest";
import { pointsLabel } from "@/components/detail-du-score";

it("écrit des points sans double signe quand les morts ne retirent rien (-0)", () => {
  expect(pointsLabel(-0)).toBe("+0,0");
  expect(pointsLabel(3)).toBe("+3,0");
  expect(pointsLabel(-3.3)).toBe("-3,3");
});
