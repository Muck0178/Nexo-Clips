# Nexo Clips

[Official website](https://nexoclips.pages.dev/) · [Patch notes](https://nexoclips.pages.dev/#updates)

Save the last moments of a game, record a full session or take a region screenshot on Windows. Nexo Clips includes per-game profiles, a local library, a video trimmer and optional Discord uploads.

**Windows x64 · [Download NexoClips-Setup-1.6.2-win-x64.exe](https://github.com/Muck0178/Nexo-Clips/releases/download/v1.6.2/NexoClips-Setup-1.6.2-win-x64.exe)**

**Download and run only the `.exe` linked above.** You can ignore all other files in the GitHub release.

**En español** · Descarga y ejecuta únicamente **NexoClips-Setup-1.6.2-win-x64.exe**. No necesitas ningún otro archivo.

[What's new in 1.6.2](https://github.com/Muck0178/Nexo-Clips/releases/tag/v1.6.2)

## Watch the trailer

https://github.com/user-attachments/assets/596bf0a1-6d47-44cb-86d8-d9c16c26b198

<details>
<summary>View the capture studio</summary>

![Capture studio showing a synthetic test signal](assets/Estudio.png)

</details>

## Install and choose a language

Run the setup executable. It includes .NET Desktop, FFmpeg, FFprobe and LibVLC. If you have the old portable version running, quit it from the system tray first. Setup offers a desktop shortcut and installs under `Videos\Nexo Clips\Programa` by default. Upgrades keep your existing installation folder.

English is the default. Switch to Spanish in **Settings → General → Language → Español**. To switch back, use **Ajustes → General → Idioma → English**. Your choice is saved immediately.

## Capture your first clip

1. Open **Studio**. General shows the selected monitor. Choose **Pin window** for a specific window or create a game profile under **Profiles → Choose .exe**. Select the game executable itself instead of the launcher.
2. Check the live preview. The live preview stays on when you switch focus to a game. Use **Hide preview** or **Show preview** below the image. This setting is remembered and does not change capture. Minimizing Nexo, hiding it in the tray or leaving Studio suspends the preview. A pinned window can be covered by other apps. A minimized game may stop producing frames. If you capture the monitor containing Nexo, you may see the window repeated in the preview.
3. Choose the replay length and click **Enable clips**. Switch back to the game. Press **Ctrl + Shift + F8** to save the available footage.
4. Open **Library** to play a clip or choose **Edit**. Drag the trim handles, preview the selection and choose the export quality to save a copy. **Delete permanently** bypasses the Recycle Bin.

| Action | Default shortcut |
| --- | --- |
| Toggle clips | Ctrl + Shift + F9 |
| Save clip | Ctrl + Shift + F8 |
| Start or stop recording | Ctrl + Shift + R |
| Select a screenshot region | Ctrl + Shift + S |
| Open or close the in-game overlay | Ctrl + Shift + O |
| Add a marker during recording | Ctrl + Shift + F10 |

Change shortcuts under **Settings → Shortcuts**. Choose a single key or a combination. Game compatibility in **Advanced** enables Windows raw input. If Windows or another app reserves a shortcut, choose a different one.

Closing the main window keeps capture running in the system tray. Double-click the tray icon to restore Nexo or choose **Quit** to exit.

## Screenshots and drag and drop

After selecting a region, press **Ctrl + V** in a chat or image editor to paste the screenshot. Nexo also saves the PNG in your library, even when another app has locked the clipboard. To keep screenshots off the clipboard, turn off **Settings → General → Copy screenshots to clipboard**.

Drag a thumbnail from **Library** or the recent list in **Studio** into a folder or an app that accepts files. For a batch, select files on the current library page and drag a selected thumbnail. Dragging offers the original files for copying, including their audio tracks. This bypasses Discord webhook compression and mixing. The destination app may enforce its own upload limit.

## Recording markers

While recording, press **Ctrl + Shift + F10** or use **Add marker** in the overlay or the bottom controls. Open the recording in the library and use the **Markers** menu to jump to a moment. Ticks on the playback timeline show the marked positions, including in the editor.

Nexo stores markers locally on this PC. Renaming the recording in Nexo keeps its markers. **High quality** and upscaled exports adjust marker times for the trim and each speed change. **Keep original quality** cuts at keyframes and leaves the markers on the original recording. Markers are stored separately from the video file.

## In-game overlay

Press **Ctrl + Shift + O** to open the overlay on the active display, even when Nexo is in the system tray. Enable replay, save a clip, start or stop recording, or take a region screenshot. The panel shows your capture source, recording time and three most recent files. Hover over a video to preview it or click to open it in Nexo. Press **Esc** to return to the game.

The highlighted control follows the capture state. Enable clips to start buffering, save a clip when footage is available, or stop while recording. The recording timer is separate from the replay status, so you can see both at a glance.

Use **Settings → Overlay** to try the menu, change the shortcut or disable it. Use windowed or borderless mode. Exclusive fullscreen games may hide the panel. Nexo uses a separate Windows window and requests exclusion from screen capture where supported. Check your capture setup before sharing sensitive material.

**Background opacity** adjusts the overlay surface while its controls stay fully opaque. Capture actions stay in place as the highlighted action changes.

## Appearance and previews

In **Settings → Appearance**, choose Graphite, OLED or Slate, pick one of six accent colors, or turn on compact spacing. The accent also applies to the HUD, editor and notifications. **Reset appearance** restores the original colors and spacing.

The sidebar uses icons with tooltips on narrow windows and when compact layout is selected.

Hover over a clip or recording in **Library** to play up to six seconds silently. Moving off the tile restores the thumbnail. Only one hover preview runs at a time. Switch off **Hover previews** in Appearance to keep static thumbnails. The live Studio preview has its own toggle.

## In-game HUD

Open **Settings → HUD** to preview the replay and recording indicators side by side. The two indicators appear side by side when both modes are active. The circular arrow means clips are enabled. The dot marks a manual recording. Choose a compact icon, an elapsed timer or the full view with the source. Size, opacity, corner and automatic dimming are adjustable. Choose the clip length in Studio. The trim timeline remains in the editor.

## Profiles, audio and performance

New game profiles inherit the current settings. General can detect registered games automatically. An explicitly selected game takes priority. Pinning a window locks capture to that window. Closing it stops the pinned capture.

In **Audio**, select an output and microphone or use Windows defaults. Set a level to zero to mute it. On supported Windows versions, window capture isolates the selected process and its children. Changing audio settings can restart the buffer.

With both sources enabled, new clips and recordings have a default mix for playback and sharing plus two isolated tracks for PC and microphone. A single enabled source uses one track. A level of zero in the capture profile disables that source.

Use **Mic** in Studio, the bottom controls or the in-game overlay to mute or unmute from that point in the capture. If the active profile has the microphone off, selecting **Mic** explicitly enables it with its last level, or 80% for a new profile. The indicator distinguishes mute, an unavailable device and an enabled mic with no recent signal.

In **Library → Edit**, adjust **PC** and **Mic** independently from 0% to 200%. The playback volume sets your listening level only. Open **Speed sections** to set independent, non-overlapping regions to ×0.5, ×1 or ×2. Unmarked time stays at ×1. Preview the edited selection before exporting. **Keep original quality** preserves the source tracks and cuts at keyframes when there are no speed or level changes. **High quality** applies the edits at the source resolution. When available, 1440p and 4K options upscale the result. Each export leaves the original intact.

Replay stores compressed video in reusable blocks in RAM. Saving remuxes the video without re-encoding. The silent 640 × 360 Studio preview is capped at 12 fps. It reads from the active replay buffer or recording when available and can fall back to a separate preview when idle or if decoding is unsupported. It does not change the resolution, frame rate or bitrate of saved footage. Native resolution avoids CPU scaling. Hardware encoding requires compatible drivers. CPU H.264 is available without a dedicated encoder.

## Storage and sharing

Media defaults to `Videos\Nexo Clips`. Change the folder under **Settings → General**. The library shows MP4, MKV and PNG files in pages of 48. Click the **magnifying glass** in Library to search across all pages. Results update as you type. Press **Esc** in the search field to clear it.

Nexo checks free space before saving or exporting and during recordings. When space runs low, it tries to finish the current recording while enough space remains to save it.

Click the star to favorite a clip, recording or photo. **Favorites** filters the current results. Favorites survive renaming and are excluded from storage cleanup. Use the selection box or Ctrl-click, Shift-click a range, or choose **Select page**. While selecting, click thumbnails to toggle them. Add or remove favorites in bulk or confirm permanent deletion. Selection resets when you leave the page.

Click the **pencil** beside a file name to rename the original on disk. Press **Enter** to save or **Esc** to cancel. The extension stays fixed and existing files are never overwritten. Nexo remembers which renamed videos are recordings on this PC.

During playback, **Space** toggles pause, **← / →** jump five seconds, **M** toggles mute and **Esc** returns to the previous view. The player remembers your volume separately from capture levels.

Preferences and logs are in `%LOCALAPPDATA%\NexoClips`.

Discord uploads are optional. No webhook is preconfigured. Keep the URL private. Upload individual files from the player or enable specific categories under **Discord**. Check the screen and audio sources first and share only authorized content. Uploads use the Nexo Clips name and logo. A size limit creates a temporary compressed copy and leaves the original intact.

**Discord → Rich Presence** is enabled by default. The Discord desktop client displays a generic status while replay or recording is active. Switch off **Show activity** to clear it. The activity never includes window or game titles, file paths or captures.

## Report a bug

Open **Report a bug**, choose a category and describe the issue. Steps to reproduce it and a Discord username are optional. Use **Attach photo** for one PNG or JPEG up to 15 MB. Check the thumbnail and remove it if it contains private information. Nexo prepares a smaller JPEG without the original filename or metadata.

**Send report** shares your text, app version and any selected image with Nexo Clips support on Discord. Logs and file paths are not attached. The draft stays in memory when you switch tabs or the request fails. Leave out passwords, webhooks and private details.

Reporting is separate from your personal Discord media uploads. The support webhook is stored as a server-side secret. Local source builds without the release client configuration have sending disabled.

## Updates

The installed version and **Check for updates** are at the bottom of Settings. Nexo checks GitHub before enabling the workspace and every six hours afterward. If the service is unreachable at startup, Nexo opens after a short timeout unless it has already detected a required update.

- **Optional** updates show a banner. Select **Later** and reopen it from the Settings footer when ready.
- **Required** updates show a centered prompt. Confirm with **Update and restart** or quit. Canceling the download returns to that prompt.

After confirmation, Nexo displays download progress, checks the signature and checksum, runs the installer silently and restarts. A success screen lists the main changes. Finish recordings, exports and uploads before confirming.

**1.6.2 is required.** Choose **Update and restart** to continue. On supported hardware, Nexo prepares audio at low priority during long MP4 recordings and reuses it if it passes validation. It still keeps the original capture files for recovery if finishing fails.

If an interrupted recording is offered for recovery after restarting, choose **Yes** to try saving it or **Cancel** to keep the temporary files. Keep the capture folder available until recovery completes.

## Development

The Windows app lives in [src](src). Start with [App](src/App) for the main window, [Capture](src/Capture) for replay and recording, or [Library](src/Library) for playback and editing. [Notifications](src/Notifications) contains the HUD. [Assets](assets) holds the icon and images.

Run the [unit tests](NexoClips.Tests) and build the [desktop QA checks](src/QA) from the repository root.

Use Windows x64, the .NET 10 SDK, and FFmpeg full with gfxcapture, ddagrab and ffprobe on PATH. Per-process audio requires Windows 10 version 2004 or newer and compatible device support.

```powershell
dotnet test NexoClips.Tests/NexoClips.Tests.csproj -c Release
dotnet build -c Release -p:QA=true
```

The QA build supports `--test`, `--integration`, `--studio-test`, `--ui-test --sample`, `--source-test`, `--alert-test` and `--recovery-test`. Run them in that order on an interactive Windows desktop. They use synthetic media and temporary settings. Run `--performance-test` to compare reserved replay capacity with encoded video bytes using synthetic footage. For the optional duration benchmark, place 12 synthetic 16-second videos in `%TEMP%\NexoBenchmark` and run `--library-benchmark`. The three passes are recorded in `result.txt` there. Normal releases exclude these diagnostics.

Run `--design-test obj/qa-design` to check the English and compact Spanish layouts and render Studio and overlay PNGs from their own controls using synthetic media.

Run `--save-benchmark obj/qa-save` to measure three remuxes from a 60-second synthetic NVENC replay. The log records save time, clip duration and file size after FFprobe checks the silent mix and two isolated audio tracks.

Run `--long-media-test obj/qa-long` to check synthetic long recording recovery, the clip save path, tail validation and stalled process cleanup.

Run `--prepared-audio-benchmark <synthetic-work-folder> obj/qa-audio` to compare recording stop times on the same fixture and check that pre-encoded audio produces identical media packets. It also compares separate and interleaved audio inputs for a five-minute replay.

Run `./publish.ps1` with PowerShell 7 and Inno Setup 6 with Spanish language support installed. The script expects LICENSE in the FFmpeg distribution root and writes the installer and checksum to `dist`. The release account uses the existing CNG key `NexoClips.Release.v1` to sign updates. Only the public key is in the repository. Publish the installer, checksum and signature together under a matching version tag. Never commit signing credentials.

Use the project version for the GitHub tag, installer name and update signature. Release builds use an ignored local client identifier at `obj/report-client.key` for the report relay. Never put a Discord webhook there.

### Marking a required release

Releases are optional by default. For a required update, add a standalone HTML comment to the GitHub release notes with the exact tag, for example `<!-- nexo-required:v1.6.2 -->`. Include a visible explanation for people using older clients. The marker applies only to that tag and never bypasses confirmation or installer verification.

The update signature is independent of Windows Authenticode. This release does not carry an Authenticode certificate.

## License

Nexo Clips is available under the [MIT License](LICENSE). See [third-party notices](THIRD-PARTY.md) for dependency licenses.
