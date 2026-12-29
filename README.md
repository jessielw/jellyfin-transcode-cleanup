# Transcode Cleanup for Jellyfin

Deletes finished transcodes whose player has disappeared.

Jellyfin normally deletes a transcode's files about a minute after its player goes silent. When FFmpeg finishes the
whole file first, that timer is lost. If the player then disappears (no network, crash, dead battery), the files stay
until Jellyfin restarts. This plugin is a stopgap until that is fixed in Jellyfin.

## Install

1. Build it: `dotnet build src -c Release`
2. Copy `Jellyfin.Plugin.TranscodeCleanup.dll` to `<jellyfin config>/plugins/TranscodeCleanup_0.1.0.0/`.
   Use the `net10.0` build for Jellyfin 12.x and `net9.0` for 10.11.
3. Restart Jellyfin.

Deleting is **off** at first. Abandoned transcodes are only listed in the Jellyfin log. When the list looks right, turn
deleting on under Dashboard, Plugins, Transcode Cleanup.

## What it deletes

Every 30 seconds it looks for transcodes where all of these are true:

- FFmpeg has finished, and it is a normal HLS stream, not live TV.
- No download is in progress.
- Nothing is playing or paused on that device, according to Jellyfin.
- The device has been silent, and has not downloaded further, for the set time (10 minutes by default, at least 5).

It then asks Jellyfin to end the transcode, which deletes its files. The plugin deletes nothing itself, and ignores
files that Jellyfin has no transcode for. If the player comes back, Jellyfin transcodes again from that point.

Jellyfin takes up to 10 minutes to notice that a player is gone, so expect up to about 20 minutes in total.

## Tested

On Jellyfin 12.4 and 10.11.0 in Docker, with scripted players and software encoding: a vanished player's files were
deleted, and a paused player and one that never reports playback kept theirs. Real player apps, hardware transcoding and
Live TV have not been tested.

GPL-3.0
