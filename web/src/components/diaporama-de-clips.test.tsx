import { act, fireEvent, render, screen } from "@testing-library/react";
import type { Schemas } from "@/api/client";
import { DiaporamaDeClips } from "./diaporama-de-clips";

const clips = ["Sam", "Elio", "Noé"].map((auteurNom, i) => ({ id: i + 1, auteurNom })) as Schemas["ClipDeLaListe"][];

describe("Diaporama de clips", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("défile, s'arrête sous le pointeur, et un clic lit le clip affiché", () => {
    // Le navigateur simulé demande moins de mouvement par défaut : le diaporama y resterait fixe.
    vi.spyOn(window, "matchMedia").mockReturnValue({ matches: false } as MediaQueryList);
    const onClip = vi.fn();
    render(<DiaporamaDeClips clips={clips} onClip={onClip} />);
    const bouton = screen.getByRole("button", { name: "Lire le clip de Sam, 1 sur 3" });

    act(() => vi.advanceTimersByTime(2500));
    expect(bouton).toHaveAccessibleName("Lire le clip de Elio, 2 sur 3");

    fireEvent.pointerEnter(bouton);
    act(() => vi.advanceTimersByTime(10_000));
    fireEvent.click(bouton);
    expect(onClip).toHaveBeenCalledExactlyOnceWith(2);
  });
});
