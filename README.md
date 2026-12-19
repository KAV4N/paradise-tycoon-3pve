# PT3-348 – Oddeliť tap na budovu od potiahnutia kamery

- Budova prijme iba krátky tap v rámci rovnakého prahu posunu, aký používa kamera. Dlhé podržanie, drag a zmena na gesto viacerými prstami tap zrušia.

## Súbory v tomto priečinku

- [`Assets/Scripts/BuildingSlot.cs`](Assets/Scripts/BuildingSlot.cs)

Importované súbory majú pribalené svoje `.meta`.

## Súvisiace súbory

- [`Scripts/CameraScript.cs`](../ZDIELANE/Assets/Scripts/CameraScript.cs)

Výrezy relevantných častí kódu sú v `Ukazky-zdielanych-zmien`.

## Manuálne overenie v landscape

1. Ťukni na budovu alebo stavebnú plochu. Má sa otvoriť príslušné okno podľa stavu hry.
2. Začni drag priamo na budove aj mimo nej. Mapa sa má posunúť bez otvorenia okna. Skús aj podržanie a pinch, kde prvý prst začína na budove.
