# C# / .NET / MSTest / xUnit Testing Patterns

Concrete patterns for C# and .NET tests in desktop and client applications.

---

## Boundaries to Mock

- **TDLib Client calls**: Mock the TDLib transport or client interface, not internal ViewModel helper methods.
- **Network / HTTP**: Use `HttpMessageHandler` stub or `Mock<IHttpClientFactory>`, not mocking raw socket primitives.
- **Filesystem**: Use `System.IO.Abstractions` or temp directory fixtures with cleanup.
- **Clock**: Use `TimeProvider` (.NET 8+) rather than `DateTime.Now`.

---

## Anti-Patterns to Flag

### 1. Mocking Concrete ViewModels or UI Elements
- **Defect**: Mocking XAML controls or ViewModels instead of testing their state directly.
- **Fix**: Instantiate the ViewModel with mock services or test drivers and assert property changes (`INotifyPropertyChanged`).

### 2. Async Void in Tests
- **Defect**: Writing `public async void TestMethod()` in MSTest or xUnit.
- **Impact**: Test runner cannot await the completion; exceptions escape untracked and tests pass falsely.
- **Fix**: Always return `Task`: `public async Task TestMethod()`.

### 3. Missing CancellationToken or Unbounded Waits
- **Defect**: Waiting indefinitely on Tasks without timeouts: `await task;`.
- **Fix**: Use timeouts in test runners or pass a timed `CancellationToken`.

### 4. Over-Mocking DTOs and Records
- **Defect**: Creating mocks of simple C# records or data classes.
- **Fix**: Use real instances with sample data.
