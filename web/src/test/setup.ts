import "@testing-library/jest-dom/vitest";
import { cleanup, configure } from "@testing-library/react";

// Sur la CI, une page peut mettre plus d'une seconde (le délai par défaut) à apparaître.
configure({ asyncUtilTimeout: 4000 });

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

// Les tests lisent l'état final : animations réduites, sauf si un test simule autre chose.
window.matchMedia ??= ((query: string) => ({
  matches: query.includes("prefers-reduced-motion"),
  addEventListener() {},
  removeEventListener() {},
})) as unknown as typeof window.matchMedia;
