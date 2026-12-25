# Private-build offline radio

The Android radio supports five locally bundled spoken episodes plus up to 20 user-imported audio files. A public source checkout intentionally contains no audio. Do not commit private files or a built APK containing them to a publicly accessible location.

Before a private Android build, place these authorized AAC/M4A files in `Assets/StreamingAssets/Radio/`:

| Local filename | Radio display title |
| --- | --- |
| `01-aramesh.m4a` | Aramash |
| `02-dharma.m4a` | Velgardhaye Dharma |
| `03-nazy-part2.m4a` | Ghesmate Dovom - Nazi Entezari |
| `04-simone.m4a` | Cheshmhaye Simone |
| `05-tosari-khor.m4a` | Toosari Khor |

The Android bridge discovers only these filenames; any missing entry is omitted, not shown as a playable item. Assets are copied into the APK's assets/Radio directory by Unity. MediaPlayer uses an asset file descriptor for uncompressed entries. If an entry is compressed inside the APK, the bridge copies it to a private seekable cache using 64 KiB chunks, never buffering an entire episode.

Verify the five entries exist in the finished APK, install the private build on a device, turn on airplane mode, open Podcast Radio, select and seek through each episode, test pause/resume and volume, close and reopen the radio, and import a separate local audio file. Imported tracks remain separate and are saved to app-private storage; the built-in source files remain ignored by Git. A Unity Editor desktop play session does not exercise the Android bridge.
