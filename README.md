# Life
Conway's Game of Life on a cross-platform [Avalonia](https://avaloniaui.net) UI (Windows, Linux, macOS).

Run: `dotnet run --project Life.csproj`

Tests: `dotnet test`

## Layout
- `src/Life.Core` — the model, no UI dependencies: the toroidal field (`Aerial`), its saved form (`AerialState`) and the `.life` JSON format (`AerialStateSerializer`).
- `Life.csproj` (repository root) — the Avalonia app: `MainWindow` and the `CellField` control that draws the field.
- `tests/Life.Tests` — xUnit tests for `Life.Core`.
