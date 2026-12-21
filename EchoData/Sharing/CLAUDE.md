# EchoData.Sharing

Dalamud-free protocol to share one background build per tag between plugins through Dalamud's data
share. Each plugin loads its own `EchoData.dll`, so the shared object holds BCL types only.
Plan: `docs/plans/archive/2026-12-20-cutscene-text-lookup.md` (T2).

## API
- `IDataShare`: `T GetOrCreate<T>(string tag, Func<T> factory)`, `void Relinquish(string tag)`.
  Plugins adapt Dalamud's plugin interface:
  ```csharp
  sealed class DalamudDataShare(IDalamudPluginInterface pi) : IDataShare
  {
      public T GetOrCreate<T>(string tag, Func<T> f) where T : class => pi.GetOrCreateData(tag, f);
      public void Relinquish(string tag) => pi.RelinquishData(tag);
  }
  ```
- `SharedBuildRegistry`: one instance per plugin, registered in the plugin's container (no static
  instance). `Acquire<T>(share, tag, build)` returns a `SharedBuildHandle<T>`; `build` gets a
  `CancellationToken` and runs once per tag on the thread pool.
- `SharedBuildHandle<T>`: `Result` is the shared `Task<T>` (same instance for every holder; a failed
  or cancelled build surfaces there). `Dispose` releases the hold; a second `Dispose` does nothing.

## Shared object
`Tuple<Task<T>, CancellationTokenSource, StrongBox<int>>`: the build, its cancellation source and
`Item3.Value` = number of plugins holding it. Once a format has been released, changing this shape or
the payload type requires a new tag (callers put a format version into the tag), otherwise older plugins
fail the host's `is T`; an unreleased format may change under its tag.

## Dalamud semantics relied on
- `GetOrCreateData` runs the generator once per tag inside a `Lazy` (concurrent callers wait and get
  the same object), checks the stored object with `is T` (mismatch throws) and counts each plugin
  once however often it calls.
- `RelinquishData` removes the plugin; the last one removes the entry and calls `Dispose` only on
  `IDisposable` objects (the tuple is not, hence the own counter in `Item3`).
- A throwing generator leaves a faulted entry that throws on every access.
- A plugin unload does not relinquish anything.

## Protocol
- The registry keeps per tag `{ Count, shared tuple }` under one lock. Acquire with `Count > 0` only
  increments `Count`; the host sees each plugin once.
- First acquire of a plugin (still under the lock, never across the build itself):
  `GetOrCreate(tag, factory)`; the factory only creates the CTS, `StrongBox<int>(1)` and
  `Task.Run(() => build(token), token)`. Joining an existing tuple increments `Item3` with a
  compare-and-swap that only succeeds while it is > 0. Seeing 0 means the last holder left between the
  host lookup and the join: `Relinquish`, then `GetOrCreate` again (at most 3 attempts; after the
  third failure relinquish once more and throw `InvalidOperationException`, so the plugin is no
  host user).
- If the share throws (type mismatch, faulted entry), `Count` stays unchanged and the exception
  reaches the caller.
- Release order of the last local handle, under the lock: remove the local entry, `Relinquish(tag)`,
  then in a `finally` `Interlocked.Decrement(Item3)` and `Item2.Cancel()` when it reaches 0. The CTS
  is never disposed: other holders may still read its token. A throwing `Relinquish` still cancels
  and its exception propagates from `Dispose`.
- An acquire of the same plugin during its own last release waits for the lock and then starts or
  joins a fresh build.

## Failure modes and caller duties
- Dalamud does not relinquish on unload: a plugin disposes every handle in its own `Dispose`,
  otherwise the build is never cancelled and the host entry stays.
- The build delegate is code of the creating plugin and keeps that plugin's load context alive
  until the build ends; builds must observe the token.
- A faulted build stays faulted for new acquirers until every holder has released it; a new acquire
  after that starts a fresh build.
- Consumers observe `Result` (await it or attach a continuation), otherwise a faulted build raises
  an unobserved task exception.
- Payload types must be runtime types (assemblies in the runtime directory). A NuGet twin of a runtime
  assembly loaded per plugin breaks `is T` across plugins. Tests check this with
  `RuntimeTypeCheck.AssertRuntimeOnly(Type)` (`EchoData.Tests/Sharing/`).

## Tests
`EchoData.Tests/Sharing/`: `FakeDataShareHost` mirrors the semantics above (`ForPlugin(name)`,
`Users(tag)`, `HasEntry(tag)`, callbacks `AfterGetOrCreate` / `BeforeRelinquish` invoked outside the
host lock, `AssertNoNonUserRelinquish()`); two registries = two plugins. Races are forced through
the callbacks and gates, never through sleeps.
