# Nexo Clips

Save the last moments of a game, record a full session or take a region screenshot on Windows. Nexo Clips includes per-game profiles, a local library, a video trimmer and optional Discord uploads.

**[Download Nexo Clips 1.3.3 for Windows x64](https://github.com/Muck0178/Nexo-Clips/releases/download/v1.3.3/NexoClips-Setup-1.3.3-win-x64.exe)** · [Release notes and checksums](https://github.com/Muck0178/Nexo-Clips/releases/tag/v1.3.3)

![Capture studio showing a synthetic test signal](Estudio.png)

## Install and choose a language

Run the setup executable. It includes .NET Desktop, FFmpeg, FFprobe and LibVLC. If you have the old portable version running, quit it from the system tray first. Setup offers a desktop shortcut and installs under `Videos\Nexo Clips\Programa` by default. Upgrades keep your existing installation folder.

English is the default. Switch to Spanish in **Settings → General → Language → Español**. To switch back, use **Ajustes → General → Idioma → English**. Your choice is saved immediately.

## Capture your first clip

1. Open **Studio**. General shows the selected monitor. Choose **Pin window** for a specific window or create a game profile under **Profiles → Choose .exe**. Select the game executable itself instead of the launcher.
2. Check the live preview. It runs only while Studio is in the foreground, even before you enable clips. A pinned window can be covered by other apps. A minimized game may stop producing frames. If you capture the monitor containing Nexo, you may see the window repeated in the preview.
3. Choose the replay length and click **Enable clips**. Switch back to the game. Preview processing stops while replay capture and recording continue. Press **Ctrl + Shift + F8** to save the available footage.
4. Open **Library** to play a clip or choose **Edit**. Drag the trim handles, preview the selection and export a copy. Fast trim uses keyframes and preserves audio tracks. **Delete permanently** bypasses the Recycle Bin.

| Action | Default shortcut |
| --- | --- |
| Toggle clips | Ctrl + Shift + F9 |
| Save clip | Ctrl + Shift + F8 |
| Start or stop recording | Ctrl + Shift + R |
| Select a screenshot region | Ctrl + Shift + S |

Change shortcuts under **Settings → Shortcuts**. Choose a single key or a combination. Game compatibility in **Advanced** enables Windows raw input. If Windows or another app reserves a shortcut, choose a different one.

Closing the main window keeps capture running in the system tray. Double-click the tray icon to restore Nexo or choose **Quit** to exit.

## Profiles, audio and performance

New game profiles inherit the current settings. General can detect registered games automatically. An explicitly selected game takes priority. Pinning a window locks capture to that window. Closing it stops the pinned capture.

In **Audio**, select an output and microphone or use Windows defaults. Set a level to zero to mute it. On supported Windows versions, window capture isolates the selected process and its children. Separate tracks keep the microphone independent, although some players play only one track. Changing audio settings can restart the buffer.

The replay buffer uses RAM. Saving remuxes the video without re-encoding. The preview uses a separate 640 × 360 stream capped at 12 fps with no audio or temporary video files. It does not change the resolution, frame rate or bitrate of saved footage. Native resolution avoids CPU scaling. Hardware encoding requires compatible drivers. CPU H.264 is available without a dedicated encoder.

## Storage and sharing

Media defaults to `Videos\Nexo Clips`. Change the folder under **Settings → General**. The library lists up to 100 recent MP4, MKV and PNG files. Preferences and logs are in `%LOCALAPPDATA%\NexoClips`.

Discord uploads are optional. No webhook is preconfigured. Keep the URL private. Upload individual files from the player or enable specific categories under **Discord**. Check the screen and audio sources first and share only authorized content. Uploads use the Nexo Clips name and logo. A size limit creates a temporary compressed copy and leaves the original intact.

## Updates

The installed version appears at the bottom of every **Settings** tab, next to the update status. Nexo checks GitHub at startup and every six hours. Both update types wait for you to click **Update and restart** before downloading or installing anything.

- **Optional** updates include **Later**. Use **Review update** at the bottom of Settings to reopen the offer.
- **Required** updates keep the banner visible until you update. There is no **Later** button. Finish your current work and confirm when ready.

Version 1.3.3 is a required release. Clients running 1.3.2 still show their existing **Later** button for this upgrade. Required banners are supported from 1.3.3 onward.

Disable clips and finish playback, recording, exports and uploads before updating. Keep Nexo in the foreground during the download. If it becomes busy or loses focus, click the button again when ready. The updater verifies the ECDSA signature and SHA-256 checksum before launching Setup with a visible progress window.

Versions 1.3.0 and 1.3.1 still use the previous automatic installer when upgrading to 1.3.3.

For manual installation, download only the setup executable. The accompanying `.sig` and `.sha256` files are for verification. The update signature is separate from Windows Authenticode. The 1.3.3 installer has no Authenticode certificate. Use Windows Installed apps to uninstall. Your media and preferences remain.

## Development

Use Windows x64, the .NET 10 SDK, and FFmpeg full with gfxcapture, ddagrab and ffprobe on PATH. Per-process audio requires Windows 10 version 2004 or newer and compatible device support.

```powershell
dotnet test NexoClips.Tests/NexoClips.Tests.csproj -c Release
dotnet build -c Release -p:QA=true
```

The QA build supports `--test`, `--integration`, `--studio-test`, `--ui-test --sample`, `--source-test`, `--alert-test` and `--recovery-test`. Run them in that order on an interactive Windows desktop. They use synthetic media and temporary settings. Normal releases exclude these diagnostics.

Run `./publish.ps1` with PowerShell 7 and Inno Setup 6 with Spanish language support installed. The script expects LICENSE in the FFmpeg distribution root and writes the installer and checksum to `dist`. The release account uses the existing CNG key `NexoClips.Release.v1` to sign updates. Only the public key is in the repository. Publish the installer, checksum and signature together under a matching version tag. Never commit signing credentials.

### Marking a required release

Releases are optional by default. For a required update, add a standalone HTML comment to the GitHub release notes with the exact tag, for example `<!-- nexo-required:v1.3.3 -->`. Include a visible explanation for people using older clients. The marker applies only to that tag and never bypasses confirmation or installer verification.

## License

Nexo Clips is available under the [MIT License](LICENSE). See [third-party notices](THIRD-PARTY.md) for dependency licenses.
