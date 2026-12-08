# Life
Conway's Game of Life on a cross-platform [Avalonia](https://avaloniaui.net) UI (Windows, Linux, macOS).

Run: `dotnet run --project Life.csproj`

Tests: `dotnet test`

## Using it
- **simulation**: start / stop / step, clear, random fill; **run N** computes N iterations at once in the background (stops early on a repeat or a dead field, stop cancels it). Click a cell to toggle it.
- **world**: width and height (3 to 200, content stays centered when resized) and *torus*: on a torus the edges wrap around, otherwise the field is a plane whose edges are walls (beyond them everything is dead; drawn with a thick border).
- **patterns**: pick a preset or import an `.rle` file, then click the field to stamp it (centered on the cell, on top of what is there). `R` / `F` rotate and flip, right click or `Esc` goes back to toggling single cells. Type a number into the digits box and press **write** (or `Enter`) to stamp it in a 5x7 pixel font.
  Presets: block, beehive, loaf, boat; blinker, toad, beacon, pulsar, pentadecathlon; glider, light/middle/heavyweight spaceship; R-pentomino, diehard, acorn; Gosper glider gun (36x9, needs a field at least 36 wide).
- **file**: save and load `.life` files.
- **language**: English or Russian (Русский). The first start follows the system language; a choice is remembered in `%APPDATA%/Life/settings.json` (`~/.config/Life` on Linux and macOS). Preset names are translated too; the command-line runner always speaks English.

## Headless runs
`src/Life.Cli` computes any number of generations without a window, for one file or a batch:

```
dotnet run --project src/Life.Cli -c Release -- gun.rle --steps 100000
dotnet run --project src/Life.Cli -c Release -- patterns --steps 5000 --out results --summary results/summary.json
dotnet run --project src/Life.Cli -c Release -- saved.life "more\*.rle" --steps 1000 --world plane --size 120x80
dotnet run --project src/Life.Cli -c Release -- digits 1991 --out seeds/1991.rle
```

- **`digits <number> [--out FILE.rle]`** draws a number in a 5x7 pixel font, one empty column between the digits, and saves it as an `.rle` seed (`<number>.rle` by default) to compute like any other input.

- **inputs**: `.life` and `.rle` files, wildcards, or folders (every `.life` and `.rle` in them). Inputs are computed in parallel (`--jobs K`); a bad file is reported and does not stop the others.
- **`--world`**: `auto` (default) puts an `.rle` pattern on the infinite plane and runs a `.life` field the way it was saved; `infinite` puts every input on the unbounded plane without edges; `torus` / `plane` use a bounded field, of `--size WxH` when given (required for `.rle`, which is stamped in the middle; a `.life` field is resized).
- **stopping**: as in the app, a run ends early when the world dies or repeats one of its last 100 generations; `--no-cycle-check` computes all N steps unless the world dies. On the infinite plane generations are compared by population and two 64-bit hashes, and a world that outgrows `--max-cells` (10 000 000 by default) stops with `limit`. `Ctrl+C` stops the runs and still writes the states reached.
- **results** go to `--out` (default `out`), one file per input under the input's name: `.life` for a bounded field, `.rle` for the infinite plane. Such an `.rle` starts with Golly's `#CXRLE Pos=x,y Gen=n` line (the top-left corner and the generation), so it opens in Golly and can be given back as an input to continue the run. Results never overwrite inputs.
- **summary**: a line per input on the console, and with `--summary FILE.json` / `FILE.csv` a file with the input, world, steps requested and done, generation, population, size (the field, or the rectangle around the live cells with its `top` / `left`), the reason of the stop (`completed`, `dead`, `cycling`, `limit`, `cancelled`, `error`), the time and the result file.
- **exit code**: 0 when every input was computed, 1 when some failed, 2 for a bad command line, 130 when interrupted.

The infinite plane (`SparseWorld`) keeps only the live cells in a hash set, so its speed depends on the population, not on the area: roughly ten million cell updates a second. A bounded field is limited to 200x200 and to 2 147 483 647 generations.

## .life format (version 2)
JSON with the cells as an [RLE](https://conwaylife.com/wiki/Run_Length_Encoded) body:
```json
{ "version": 2, "rows": 33, "columns": 33, "toroidal": true, "generation": 0, "cells": "bo$2bo$3o!" }
```
`rows` is the height (the model's `XDimension`), `columns` the width (`YDimension`); RLE lines are rows from top to bottom.
Files of version 0.1 (`{"Version":"0.1","XDimension":..,"YDimension":..,"Aerial":[[..]]}`) still load as a torus at generation 0.

`.rle` import accepts the Golly/LifeWiki format with Conway's rule (`B3/S23`, `23/3` or no rule); `#N` names the pattern.

## Layout
- `src/Life.Core` — the model, no UI dependencies: the field on a torus or a plane (`Aerial`), its snapshot (`AerialState`), the `.life` format (`AerialStateSerializer`), RLE (`Rle`), stampable figures (`Pattern`, `Presets`), numbers in a 5x7 font (`DigitFont`), the unbounded plane (`SparseWorld`).
- `Life.csproj` (repository root) — the Avalonia app: `MainWindow` and the `CellField` control that draws the field and the stamp preview; texts in `Strings.resx` / `Strings.ru.resx`, the language in `Localization.cs`. Messages of `Life.Core` are in `src/Life.Core/Messages*.resx`.
- `src/Life.Cli` — the headless runner: command line (`Options`), the number seeds (`DigitsCommand`), inputs (`InputResolver`), one run (`Job`), reports (`Summary`).
- `tests/Life.Tests` — xUnit tests for `Life.Core` and `Life.Cli`.
