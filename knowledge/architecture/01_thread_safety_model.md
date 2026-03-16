# Thread Safety Model — Deep Architecture Analysis

## The Three-Layer Synchronization Model

Spectre.Console uses three layers of synchronization to ensure thread safety:

### Layer 1: Exclusivity Mode (Outermost — Global Mutex)

**Class**: `DefaultExclusivityMode`
**Mechanism**: `SemaphoreSlim(1, 1)` with `Wait(0)` (non-blocking try-acquire)

```
If semaphore is already held → throws InvalidOperationException:
"Trying to run one or more interactive functions concurrently.
Operations with dynamic displays (e.g. a prompt and a progress display)
cannot be running at the same time."
```

**Who acquires it**:
- `LiveDisplay.StartAsync` → calls `_console.RunExclusive(...)`
- `Progress.StartAsync` → calls `_console.RunExclusive(...)`
- `Status.StartAsync` → delegates to `Progress.StartAsync` → calls `_console.RunExclusive(...)`
- All prompts → call `_console.RunExclusive(...)`

**Key behavior**: Non-blocking! Uses `Wait(0)` which returns immediately. If the semaphore is already held, it does NOT block/deadlock — it throws immediately. This is by design to prevent silent deadlocks.

**Impact**: Only ONE live component (Progress, Status, LiveDisplay, or Prompt) can be active on a single `IAnsiConsole` instance at any time.

### Layer 2: Component-Level Locks (Per-Session State Protection)

Each live component has its own lock for internal state:

| Component | Lock | Protects |
|-----------|------|----------|
| `LiveDisplayContext` | `Lock` property | LiveRenderable updates, refresh |
| `DefaultProgressRenderer` | `object _lock` | Update(), Started(), Completed(), Process() |
| `LiveRenderable` | `object _lock` | SetRenderable(), shape tracking |
| `ProgressContext` | `Lock _taskLock` | Task list mutations (add/remove) |
| `ProgressTask` | Lock-based | Value, MaxValue, Description, samples |
| `ProgressTaskState` | `Lock` | Key-value dictionary |
| `SpinnerColumn` | `Lock` | Spinner property, max-width cache |

**Key insight**: Even within a single Progress session, multiple threads can safely call `task.Increment()` on different `ProgressTask` instances because each task has its own lock.

### Layer 3: Render Lock (Innermost — Console Output Protection)

**Class**: `AnsiConsoleFacade`
**Mechanism**: `Lock _renderLock`

```csharp
// Every write operation:
lock(_renderLock)
{
    GetBackend().Write(renderable);
}
```

This prevents interleaved ANSI sequences from corrupting terminal output. Multiple threads can queue renderables, but actual console I/O is serialized.

## What Combinations Are Blocked

| Outer | Inner | Result |
|-------|-------|--------|
| LiveDisplay | Progress | ❌ InvalidOperationException |
| LiveDisplay | Status | ❌ InvalidOperationException |
| LiveDisplay | LiveDisplay | ❌ InvalidOperationException |
| LiveDisplay | Prompt | ❌ InvalidOperationException |
| Progress | LiveDisplay | ❌ InvalidOperationException |
| Progress | Status | ❌ InvalidOperationException |
| Progress | Progress | ❌ InvalidOperationException |
| Progress | Prompt | ❌ InvalidOperationException |
| Status | Progress | ❌ InvalidOperationException |
| Status | Status | ❌ InvalidOperationException |
| Status | Prompt | ❌ InvalidOperationException |

## What IS Thread-Safe Within Components

| Operation | Thread Safe? | Notes |
|-----------|-------------|-------|
| Multiple `ProgressTask.Increment()` from different threads | ✅ Yes | Each task has own lock |
| `ProgressContext.AddTask()` from background thread | ✅ Yes | Protected by `_taskLock` |
| `ctx.Refresh()` from any thread | ✅ Yes | Writes ControlCode.Empty |
| `LiveDisplayContext.UpdateTarget()` from callback | ✅ Yes | Uses context Lock |
| `StatusContext.Status = "..."` from callback | ✅ Yes | Delegates to ProgressTask |
| `AnsiConsole.Write()` during LiveDisplay | ✅ Yes | Injected before live content |

## The Lock Type
Newer Spectre.Console code uses .NET 9's `System.Threading.Lock` type. Older code uses `object` with `lock` statements. `LockFactory.Create()` abstracts this distinction.

## Testing Considerations
`TestConsole` uses `NoopExclusivityMode` which does NOT enforce the semaphore. This means tests won't catch exclusivity violations. If you need to test exclusivity behavior, you must test against a real `AnsiConsole` or implement a custom `IExclusivityMode`.

## Custom IExclusivityMode
You CAN provide a custom implementation that allows re-entrancy, but this is DANGEROUS because:
1. Two render hooks would fight over cursor positioning
2. SegmentShape tracking would be corrupted
3. The terminal output would be garbled

The only safe way to "nest" live components is to NOT use the built-in components and instead build custom `IRenderable` trees within a single `LiveDisplay` session.
