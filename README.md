# Playtest Ink

Capture a frame in Unity, annotate it and save a local report. The overlay starts automatically in Play Mode and desktop development builds. You can use it without adding a prefab, editing a scene or referencing the package from game code.

## Install from GitHub

Use this URL in Unity Package Manager.

```text
https://github.com/jeslinger/playtest-ink.git#main
```

The repository is private. Each developer or build agent needs read access and a Git client that can authenticate with GitHub without a prompt. Keep credentials out of the URL. If migrating from an embedded copy, back up any custom changes and move the old folder out of `Packages/` before installing.

1. In Unity 6, open **Window → Package Manager**, choose **+ → Install package from Git URL**, paste the URL above and select **Install**.
2. Under **Project Settings → Player → Active Input Handling**, enable **Input System Package (New)** or **Both**. Restart the Editor if prompted. The package declares its Input System and built-in module dependencies.
3. Enter Play Mode, focus the Game view and press **F8** with a keyboard and mouse connected. For a standalone player, enable **Development Build** on Windows x64, macOS or Linux x64.

## Update

In Package Manager, select **In Project → Playtest Ink → Update**. You can also install the same Git URL again. Unity records the resolved commit in `Packages/packages-lock.json`. Commit that file and `Packages/manifest.json` in the consuming project to keep the team on the same revision.

For a fixed revision, replace `#main` with `#` followed by a full commit hash. To contribute a change, edit a separate clone of this repository, update the version in `package.json` when releasing and push the changes to `main`. Keep the manifest at the repository root and retain Unity's `.meta` files.

## Capture and save

Choose a swatch for the next pen stroke (**P**), arrow (**A**), box (**R**) or text label (**T**). Press **N** to add a report note, **Enter** to apply text, **Cmd/Ctrl + Z** to undo a mark or **Esc** to cancel an edit or close the overlay.

**Save** or **Cmd/Ctrl + Enter** writes a timestamped folder containing `original.png`, `marked.png` and `report.json`. Open the overlay and choose **Reports** to see the active folder.

- In the Editor, reports go in `PlaytestFeedback/` beside `Assets/`. A development build inside a Unity project uses the nearest enclosing project root.
- A standalone build outside a project uses `Application.persistentDataPath/PlaytestFeedback/`.
- To keep captures out of Git, add `/PlaytestFeedback/` to the Unity project's own `.gitignore`. The package does not change your repository settings.

Reports include screenshots, notes, annotation colors and positions, scene and build details, and recent warnings and errors. Camera metadata and paused 3D physics hits are optional. If Git is available, the Editor attempts to record the current commit. Review reports before sharing them.

## Optional integration

By default, the overlay uses `Camera.main` when available and pauses scaled time. With fixed-update input, the game stays live so input can continue. With manual input processing, the host must continue pumping input while annotating.

If F8 conflicts with another shortcut or your simulation must stay live, set the relevant options in your own bootstrap component. For a custom assembly definition, reference `Eslinger.Playtest` and, when using the key enum, `Unity.InputSystem`. Guard integration code because the overlay is excluded from release builds and unsupported players.

```csharp
void Awake()
{
#if UNITY_EDITOR || (DEVELOPMENT_BUILD && UNITY_STANDALONE)
    Eslinger.Playtest.PlaytestInk.CaptureKey = UnityEngine.InputSystem.Key.F9;
    Eslinger.Playtest.PlaytestInk.MayPause = () => false;
#endif
}
```

The overlay does not consume gameplay input automatically. Use `PlaytestInk.BlocksInput` to skip gameplay controls while continuing any required network or simulation work. Use `HasFrame` to suppress competing overlays and `DeferCursor` if your game manages cursor locking.

Other optional hooks include `CaptureCamera` for camera metadata and raycasts, `CanOpen` to control capture availability and `Context` to supply a string for the report. Settings reset at the start of each play session. Clear callbacks when their owning objects are destroyed.
