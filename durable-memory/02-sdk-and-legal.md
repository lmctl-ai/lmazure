# SDK pins and legal inventory

`global.json` pins .NET SDK **10.0.404** (runtime and ILCompiler 10.0.15; 10.0.402 shipped ILCompiler
10.0.13, flagged by GHSA-p3jp-9v83-76w9), with roll-forward disabled.
`src/LmAzure/LmAzure.csproj` targets net10.0; `packages.lock.json` is restored in
locked mode. Azure package pins (all MIT):

| Package | Version |
| --- | --- |
| Azure.Core | 1.63.0 |
| Azure.Identity | 1.21.0 |
| Azure.ResourceManager | 1.14.0 |
| Azure.Storage.Blobs | 12.30.1 |
| Azure.Storage.Queues | 12.28.1 |

`sdk.lock` pins `lmcode-go` commit `2027887521b3d34a44e67849070bf7e39df11b1d`, and
`csharp-sdk.lock` pins `lmcode-csharp` commit `931e0edc73bf732fa8cb67316fee2acea764cc8a`.
Do not move it to 3c575d2 or later without porting `Program.cs`: those SDK sources no longer
define `LmCode.Reports` (`ReportError`/`ReportOk`), which broke every CI build.
`scripts/sync-sdk.py --ensure` verifies its archive/source hashes and the local VM
allocation-checkpoint patch. SDK sources compile directly into the host; no
separate lmcode managed assembly or .NET runtime installation is needed by users.

`THIRD_PARTY_NOTICES`, `src/LmAzure/Resources/licenses/` and `--notices` retain
Azure, .NET, Arrow, OpenSSL/zlib and SDK notices. Apache.Arrow 22.1.0 is transitive;
its Apache-2.0 license and upstream NOTICE are embedded. GCC runtime components
use the GCC Runtime Library Exception; its license and exception are embedded.
Do not remove embedded notices or alter package/SDK pins without rebuilding and
checking NativeAOT/trimming warnings, schema agreement and the DSL budget cases.
