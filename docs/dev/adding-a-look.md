# Adding a Look

> Read this before adding a look a host can pick (CAP-07). Copy the Winter holidays files as a start. No file every look
> shares changes, except the two lists in steps 1 and 6.

1. `src/PickAName.Core/Sessions/SessionLook.cs`: put its value where its comment is (the order is the picker's), with `[Season(...)]` if it is seasonal. A holiday look goes before the four season looks: the first one in season is the default look. Add it to `AC_07_30` in `LookSeasonTests` too. `SpaceLaunch` becomes `space-launch` in every file name and selector below.
2. `src/PickAName.UI/Components/Looks/SpaceLaunchLook.razor`: its label, fonts, winner's words, phone badge and still scene.
3. `src/PickAName.UI/wwwroot/css/looks/space-launch.css`: a `body:has([data-look="space-launch"])` block that sets every variable, then its scene, items, winner and phone. Start its selectors with `[data-look="space-launch"][data-look]`, so they win over `looks.css`.
4. `src/PickAName.UI/wwwroot/js/looks/space-launch.js`: its board shape. `nameboard.js` describes each setting.
5. `src/PickAName.UI/wwwroot/looks/space-launch.svg`: its picture, 160 by 90. The picker crops 10 off the top and bottom.
6. `tests/PickAName.E2ETests/PageObjects/Looks.cs`: a constant and a line, in the same place in the order; a holiday look's line also names the season look on offer that day (`Alongside`). Every look test then runs for it. Add its name to `Looks` in `tools/load/PickAName.LoadTest/Program.cs`.
7. `LookRegistryTests`: a row with its label. Run `./tools/worktree.sh verify --unit "ClassName~LookStylesGuardTests|ClassName~LookRegistryTests"`; it names any part that is missing.
8. Look at every screen at 1366×768, 1920×1080 and 375×667, with 1, 12 and 500 names, with a winner and with reduced motion. To see a seasonal look: `curl -X POST <ui>/api/test/season-day -H 'Content-Type: application/json' -d '{"day":"2026-10-15"}'`.
