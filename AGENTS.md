# AGENTS.md

lmazure is a public MIT Azure SDK host (.NET 10 NativeAOT plus a Go port) on the pinned
lmcode SDKs. Start at [durable-memory/index.md](durable-memory/index.md) for overview,
build/test commands (`bash test.sh`, `bash test-go.sh`), release flow and current status.

Rules: never commit secrets or Azure subscription data; all tests use fakes; keep
`csharp-sdk.lock` compatible with `src/LmAzure/Program.cs` (see durable-memory/02-sdk-and-legal.md);
update durable-memory notes when behaviour or pins change.

## Relationships

```repo-map
repo: lmctl-ai/lmazure
depends_on: lmctl-ai/lmcloud, lmctl-ai/lmcode-go, lmctl-ai/lmcode-csharp
```
