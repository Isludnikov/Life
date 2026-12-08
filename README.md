# Life
Conway's Game of Life on a cross-platform [Avalonia](https://avaloniaui.net) UI (Windows, Linux, macOS).

Run: `dotnet run --project Life.csproj`

Tests: `dotnet test`

## Using it
- **simulation**: start / stop / step, clear, random fill; **run N** computes N iterations at once in the background (stops early on a repeat or a dead field, stop cancels it). Click a cell to toggle it.
- **world**: width and height (3 to 200, content stays centered when resized) and *torus*: on a torus the edges wrap around, otherwise the field is a plane whose edges are walls (beyond them everything is dead; drawn with a thick border).
- **patterns**: pick a preset or import an `.rle` file, then click the field to stamp it (centered on the cell, on top of what is there). `R` / `F` rotate and flip, right click or `Esc` goes back to toggling single cells.
  Presets: block, beehive, loaf, boat; blinker, toad, beacon, pulsar, pentadecathlon; glider, light/middle/heavyweight spaceship; R-pentomino, diehard, acorn; Gosper glider gun (36x9, needs a field at least 36 wide).
- **file**: save and load `.life` files.

## .life format (version 2)
JSON with the cells as an [RLE](https://conwaylife.com/wiki/Run_Length_Encoded) body:
```json
{ "version": 2, "rows": 33, "columns": 33, "toroidal": true, "generation": 0, "cells": "bo$2bo$3o!" }
```
`rows` is the height (the model's `XDimension`), `columns` the width (`YDimension`); RLE lines are rows from top to bottom.
Files of version 0.1 (`{"Version":"0.1","XDimension":..,"YDimension":..,"Aerial":[[..]]}`) still load as a torus at generation 0.

`.rle` import accepts the Golly/LifeWiki format with Conway's rule (`B3/S23`, `23/3` or no rule); `#N` names the pattern.

## Layout
- `src/Life.Core` — the model, no UI dependencies: the field on a torus or a plane (`Aerial`), its snapshot (`AerialState`), the `.life` format (`AerialStateSerializer`), RLE (`Rle`), stampable figures (`Pattern`, `Presets`).
- `Life.csproj` (repository root) — the Avalonia app: `MainWindow` and the `CellField` control that draws the field and the stamp preview.
- `tests/Life.Tests` — xUnit tests for `Life.Core`.
