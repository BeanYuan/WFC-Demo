# WFC Demo

Two Wave Function Collapse generators in Unity, with a step-by-step viewer:

- Island: terrain heights on an island, with two walkable trails from the east and west coasts to the summit.
- Interior: an apartment floor plan (rooms, doors) and its furniture, always walkable from the entrance.

## Requirements

- Unity 6000.3.10f1, Built-in Render Pipeline, no extra packages.
- macOS or Windows. The Windows build command below also needs the Windows Build Support module.

## Run

1. In Unity Hub, Add > Add project from disk, pick this folder and open it with 6000.3.10f1.
2. Open `Assets/Demo.unity` and press Play.

| Input | Action |
|---|---|
| Back / Next buttons | Step through the generation |
| `R` | Next seed |
| `Tab` | Switch island / interior |
| Right mouse drag | Rotate view |
| Scroll wheel | Zoom |
| `Esc` | Quit (built player only) |

The starting seed is the `Seed` field on the `WFC Demo` object (default 17). Tick `Indoors` to start with the
interior. A built player starts with the interior when run with `-interior`.

### Steps

Island, 9 steps: coastline, fixed trail heights (gold = east, red = west), wave after the first propagation,
wave halfway (gray = undecided), finished terrain, entries and summit, east route, west route, both routes.

Interior: empty 3x3 grid, one step per WFC layout decision, finished layout, walls and doors (yellow = entrance),
one step per furniture piece, walkability check (yellow dots = cells reachable from the entrance).

## Code

| File | Role |
|---|---|
| `Assets/Scripts/Wave.cs` | Generic WFC solver: propagation, lowest-entropy collapse, backtracking |
| `Assets/Scripts/Island.cs` | Island generator |
| `Assets/Scripts/Apartment.cs` | Interior generator |
| `Assets/Scripts/WfcDemo.cs` | Draws the output and each step, input and UI |
| `Assets/Scripts/Contours.cs` | Turns the height grid into smooth terrace meshes (blur + marching squares) |
| `Assets/Scripts/Look.cs`, `Meshes.cs`, `Assets/Resources/*.shader` | Colours, lighting, sea, simple meshes |
| `Assets/Editor/BuildWfcDemo.cs` | Automated checks and the Windows build |

Design choices:

- The solver backtracks on a contradiction instead of restarting, so it always finds a solution if one exists.
  The grids are small enough for this to be fast.
- Island: the two trails are fixed first, rising at most 1 per step. Cells next to a trail must differ from it by
  2 or more, so the trail is the only walkable way up. Every other cell can only take heights near a cone-shaped
  target, which keeps the overall shape predictable while WFC adds local variation.
- Interior: a WFC state is a whole room (use + rectangle) instead of a tile. Rules that can't be written as
  pairwise constraints (every room present, doors and furniture fit) are checked on the finished layout, and
  failure makes WFC backtrack.
- All randomness comes from `System.Random(seed)`, so a seed always gives the same result.

## Reproducing the results

The report uses seeds 17 and 19. To see a figure, set `Seed` on the `WFC Demo` object, press Play and click Next
up to the step shown in the report.

### Correctness checks

Close the project in the Unity Editor first (Unity can't open the same project twice), then run from the
project folder:

```
UNITY -batchmode -projectPath . -executeMethod BuildWfcDemo.Validate -logFile -
```

where `UNITY` is

- macOS: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`
- Windows: `"C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe"`

It writes no files. It passes with exit code 0 and `WFC_VALIDATE_OK` in the log, which also prints the time taken
and how many different entry and summit positions appeared.

Tested seeds: island 0–511 plus `int.MinValue`, `-1` and `int.MaxValue` (515 seeds), interior 0–99. Other seeds
are not tested. If a generator fails it throws an exception rather than returning a broken result.

What is checked:

- Island: two trails that meet only at the summit. Each starts on its own coast at sea level, rises 0 or 1 per
  step, and is the only walkable path. The summit is the highest cell. Seed 17 has summit height 25, seed 19 has
  27. Across seeds there are at least 20 different entry cells and 12 different summit cells.
- Interior: all 9 pieces placed, each furniture group follows its rule, no piece blocks a door, and every free
  cell and every piece's front is reachable from the entrance.
- Step-by-step view (seed 17): frames only add decided cells, every Next changes the scene, and Back restores
  each earlier step exactly.

### Windows build (optional)

```
UNITY -batchmode -projectPath . -executeMethod BuildWfcDemo.Build -logFile -
```

Runs the same checks, then writes `island.png`, `interior.png` and `Windows/WFC Demo.exe` into
`../WFC Demo Builds/`, next to the project folder. Note that it rebuilds and overwrites `Assets/Demo.unity` and
changes Player Settings.
