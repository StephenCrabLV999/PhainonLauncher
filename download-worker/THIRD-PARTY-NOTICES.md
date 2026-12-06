# Download engine notices

The optional worker is part of PhainonLauncher. It runs as a separate process only in full mode.

- Starward.Core, Starward.GameInstall, Starward.Setup.Core: Scighost/Starward, MIT. Source and local adaptations are included under `vendor/Starward`; see Starward-LICENSE.txt and UPSTREAM.md.
- HDiffPatch / hpatchz 5.1.3: Copyright (c) 2012–2025 housisong, MIT; see HDiffPatch-LICENSE.txt. Original binaries: https://github.com/sisong/HDiffPatch/releases/tag/v5.1.3 . Source: https://github.com/sisong/HDiffPatch/tree/v5.1.3 . The build verifies the pinned archive and executable SHA-256.
- Starward.SharpSevenZip 2.0.130: Copyright Markovtsev Vadim and Jérémy Ansel; LGPL-3.0-or-later; see SharpSevenZip-LICENSE.txt. Corresponding source repository and revision are in the NuGet metadata: https://github.com/JeremyAnsel/SharpSevenZip/tree/9b2379be603a9d4ebff06c56944f87f0c623f8db . This library is dynamically linked and may be replaced with a compatible build.
- Native 7-Zip libraries: Igor Pavlov and contributors; LGPL with BSD-licensed portions and unRAR restrictions. License and source distribution information: https://www.7-zip.org/license.txt and https://www.7-zip.org/download.html . The unRAR code may not be used to develop a RAR-compatible archiver. Phainon uses these libraries for extraction only.
- ZstdSharp.Port: MIT, https://github.com/oleg-st/ZstdSharp .
- Google.Protobuf and Grpc.Core.Api: BSD-3-Clause / Apache-2.0, https://github.com/protocolbuffers/protobuf and https://github.com/grpc/grpc-dotnet .
- Dapper: Apache-2.0, https://github.com/DapperLib/Dapper .
- Microsoft.Extensions.Http, Microsoft.Data.Sqlite, System.Threading.RateLimiting: MIT, https://github.com/dotnet . SQLite is in the public domain; SQLitePCLRaw is Apache-2.0, https://github.com/ericsink/SQLitePCL.raw .
- Polly: BSD-3-Clause, https://github.com/App-vNext/Polly .
- Vanara: MIT, https://github.com/dahall/Vanara .
- FusionCache: MIT, https://github.com/ZiggyCreatures/FusionCache .

Exact dependency versions and transitive dependencies are recorded in Phainon.DownloadWorker.deps.json. These notices do not grant rights to game assets or change the licenses of original plugins.
