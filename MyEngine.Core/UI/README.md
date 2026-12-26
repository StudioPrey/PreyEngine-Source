# In-game UI: core, scene adapter and persistence

Implemented on October 9, 2026: cached layout, clipping, single primary-pointer capture, solid graphics,
basic button behavior, multiple screen-space canvases, and Scene/Prefab persistence.
RuntimeGame and EditorApp host the adapter and MonoGame solid-rectangle renderer. The editor supports
creation, Inspector editing, picking, movement, resizing and undo/redo. Texture binding, text rendering,
keyboard focus and advanced widgets are not implemented.

The detailed Persian usage guide is `USER_GUIDE.fa.md` in this directory. It covers menus, every exposed
field, anchor examples, input ownership, script lifecycle, persistence and troubleshooting.

## Ownership and ordering

- Create one `UiSceneAdapter` per scene **and viewport**. Dispose it when that scene/viewport is replaced.
  UI geometry and input state are never shared through static fields or written to `Transform`.
- Attach one `UiCanvas` to the canvas owner. Attach `UiRect` to layout objects; `UiImage` produces a solid
  fill, and `UiButton` provides a code-subscribed `Clicked` event and interaction tints.
- Canvas order is ascending `SortOrder`, then `Owner.Id`. Within each canvas, drawing follows
  `Transform.Children` depth-first; pointer testing traverses the same sequence backwards. Give
  overlapping canvases distinct sort orders when their relative layering is semantically important:
  prefab instantiation intentionally generates new object IDs.
- Ancestors without `UiRect` are transparent groups. Disabled objects/rectangles prune descendants.
  Nested canvases begin a separate screen-space coordinate/clip boundary and inherit ancestor activation.
- Set `UiRect.RaycastTarget = false` for a layout-only container. A noninteractable button still blocks
  pointer input if its rectangle does. Invisible image color does not implicitly disable hit testing.
- `ClipChildren` intersects descendant clips. The canvas boundary always clips. Draw commands and hits
  use the same computed clip. Rectangles use half-open edges and empty rectangles never hit.
- `OffsetMin/Max` specify edges relative to the two anchors. `Pivot` is retained as an authoring reference;
  changing it alone does not alter already specified edges. Coordinates grow right/down.

## Host contract

`Prepare(origin, pixelSize, safeAreaPixels)` updates layout/draw lists for a noninteractive preview.
The optional safe area is in **viewport-local pixels**; canvas layout uses it only if `UseSafeArea` is true.

`Update(origin, pixelSize, windowPointer, safeAreaPixels)` prepares layout, maps window coordinates into
each canvas, samples the pointer once, and refreshes the frame after click callbacks. This handles
destroying/reparenting UI from a callback. Query `ConsumesPointer` afterwards; it includes the release
frame of a captured drag outside the UI. `ResetInput()` is required on focus loss/input ownership changes.
Callback-driven recursive Update/Prepare/Render calls are rejected; resetting/disposal is supported.

Both hosts sample input/time, update UI through UiPointerSession, then update gameplay, and prepare again
before rendering. Hosts call Input.ConsumePrimaryPointer when the session consumes a gesture. The adapter
itself does not modify global Input; keyboard, secondary buttons and raw touch APIs remain unfiltered.

`Render(IUiRenderer)` submits one pass per canvas. The backend must apply viewport origin/scale,
honor clips, preserve submission order and restore graphics state. Call it outside an existing world
SpriteBatch pass. Frame/tree/draw buffers are adapter-owned views; do not mutate them or retain command
spans across updates. `IRenderer2D` is unchanged.

## Persistence and compatibility

New DTO tags are `UiCanvas`, `UiRect`, `UiImage`, and `UiButton`. They include component `Enabled` and all
current authored fields. Computed rectangles, pointer state and event delegates are never serialized;
game scripts must subscribe to buttons in their lifecycle after load/clone.

The optional `SiblingIndex` is emitted only for descendants of UI canvas/rectangle objects, including
ordinary grouping objects. Loading restores those sibling positions without changing local transforms
or the scene's flat object list. Missing metadata keeps the existing file-order behavior. World-only
JSON omits the property. Scene clone, prefab instances and component undo snapshots reuse these DTOs.

Legacy `RectTransform`, `Canvas`, `UIImage`, `UIText`, `UIButton` still load as inert compatibility entries,
as in the existing engine; this is not a migration of their removed UI data. New `Ui*` files require the
updated engine; older binaries do not recognize the new type tags.

## Validation

From `src`:

```powershell
dotnet run --project tests/UiRegression -c Release
dotnet run --project tests/RuntimeRegression -c Release
dotnet build ../MyEngine.sln --no-restore
```

The UI runner covers core layout, adapter behavior, persistence, editor authoring/undo and pointer sessions.
Both stable core and scene-adapter paths measured 0 allocated bytes over 1,000 warmed frames. This does
not include scene edits, collection growth, serialization, callbacks or a future GPU/text backend.
RuntimeRegression compiles the existing RuntimeBench sources against current Core, keeping its outputs
under `src`; all 124 existing visibility assertions passed and behavioral/render fingerprints matched
the pre-change benchmark. Full solution build passed with the existing MonoGame content-reference warning.
