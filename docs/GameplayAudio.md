# Gameplay audio verification

BlunderKind uses the eight WAV clips in [sounds](../sounds). They first appear in commit `ffbae24`, deposited with the game review and engine update. Each file contains only format and PCM data chunks. Neither the files nor the commit records the creator, upstream source, or redistribution terms. Record those details and any required attribution before distributing a build containing the clips. [Licensing and distribution](Licensing.md)

Public beta packages use `-p:IncludeGameplayAudio=false` on Windows and Android until the clip redistribution terms are recorded. Local development builds include audio by default.

## Package checks

Run the verifier from the repository root with Python 3. It validates the source format and prints the SHA-256 of each clip. The Windows and iOS checks compare the packaged files with the source. The Android check also confirms the APK stores the WAVs uncompressed so the app can open them as asset file descriptors.

```sh
python tools/packaging/Test-GameplayAudio.py --windows /path/to/publish --android /path/to/BlunderKind.apk
```

The Windows x64 publish and signed Android x64 Debug APK passed this check. Use each package flag independently or combine them. Check an Apple build with `python tools/packaging/Test-GameplayAudio.py --ios /path/to/BlunderKind.app`. Check the packages intended for distribution because a different build or package tool can change how assets are stored.

## Playback checks

On each target, run the installed app at an audible media volume. Start a local two-player game with gameplay sounds enabled in **Settings → Appearance**.

| Action | Expected cue |
| --- | --- |
| Make quiet moves for White and Black | `wmove.wav` and `bmove.wav` |
| Capture a piece, castle, and promote a pawn | `capture.wav`, `castle.wav`, and `promo.wav` |
| Give check and deliver checkmate | `check.wav` and `mate.wav` |
| Agree to a draw or play to stalemate | `draw.wav` |

Only one cue should play for each event. A promotion with check uses the promotion cue and a mating move uses the mate cue. Enable **Mute gameplay sounds**, save the setting, and make a move. Restart the app and confirm mute persists. Turn mute off, save, and confirm playback resumes. Repeat one move after leaving and returning to the Android or iOS app. On an iPhone or iPad, check that the cues respect silent mode and mix with other audio.

The Linux cloud check verified cue selection through the shared game flow. The signed APK also ran on a software-emulated Android 9 x64 test image configured with unencrypted disk-backed storage. The emulator output and Android media metrics confirmed the white and black quiet-move cues and the checkmate cue. A quiet move after force-stopping and reopening the app produced no gameplay cue with mute saved. Turning mute off and continuing the game restored playback.

Full playback checks on an Android device, Windows, and iOS remain open. The software-only Android 15 emulator lost its package and audio services after a system-server watchdog timeout. The iOS host compiled against Apple’s reference assemblies on Linux. Packaging and playback checks for an actual iOS bundle require Xcode and an iOS runtime.
