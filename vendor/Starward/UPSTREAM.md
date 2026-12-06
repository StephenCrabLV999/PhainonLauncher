# Starward download engine

Source: https://github.com/Scighost/Starward
Pinned commit: eb044b1 (the full source archive is recorded in build provenance).
License: MIT, see LICENSE. Copyright notices are retained.

Local adaptation: target .NET 10; dependency versions compatible with .NET 10; capped concurrency; confined to the optional Phainon.DownloadWorker process. No Starward UI or account storage is used. The worker only starts in full mode.
