---
name: sqlite-database-expert
risk_level: MEDIUM
description: Expert in Windows & Telegram TDLib database architecture, embedded SQLite persistence, and secure offline-first storage for PureGram Desktop (Unigram).
version: 2.2.0
tags: [database, sqlite, telegram, unigram, tdlib, storage, transactions, windows]
---

# Windows & Telegram TDLib Database Expert (PureGram Desktop)

## 1. Overview & Architectural Scope

This skill governs embedded database architecture, persistence design, and storage optimization for **PureGram Desktop (Unigram)**.

### Core Architecture in Unigram
Unlike monolithic clients that implement raw SQLite queries in the application layer, PureGram Desktop delegates its primary messaging database and cache to **TDLib (Telegram Database Library)**:
- **TDLib SQLite Engine**: High-performance embedded SQLite compiled inside `Libraries/tdlib` with full database encryption, WAL mode, and binary log synchronization (`td.binlog`).
- **Client Cache & Local Settings**: Managed through Windows `ApplicationData.Current.LocalSettings` and `LocalFolder`, plus local indexed storage for user preferences and custom caches.
- **Client Service Layer (`Telegram/Td/`)**: Provides type-safe async bindings between the C# ViewModel layer and the native database coordinator.

---

## 2. Core Persistence Patterns

### 2.1 Asynchronous Database Access
- **Rule**: Never invoke synchronous storage operations on the UI thread.
- All TDLib database queries and local file reads must be awaited asynchronously via `async/await` and `Task`:
```csharp
public async Task<Messages> LoadHistoryAsync(long chatId, long fromMessageId, int limit)
{
    var response = await _clientService.SendAsync(new GetChatHistory
    {
        ChatId = chatId,
        FromMessageId = fromMessageId,
        Offset = 0,
        Limit = limit,
        OnlyLocal = true // Queries local TDLib SQLite database
    });

    return response as Messages;
}
```

### 2.2 Local C# SQLite Persistence (If Applicable)
When implementing secondary local tables or caching mechanisms using `Microsoft.Data.Sqlite` or `sqlite-net`:
- **Parameterized Queries**: Always use indexed or named parameter bindings to prevent SQL injection:
```csharp
using var command = connection.CreateCommand();
command.CommandText = "INSERT OR REPLACE INTO UserPreferences (Key, Value) VALUES (@key, @value)";
command.Parameters.AddWithValue("@key", key);
command.Parameters.AddWithValue("@value", value);
await command.ExecuteNonQueryAsync();
```
- **Connection Lifecycle & Disposal**: Wrap connections and commands in `using` blocks to prevent unmanaged handle leaks on Windows.
- **Atomic Transactions**: Always wrap multi-step local writes in database transactions:
```csharp
using var transaction = connection.BeginTransaction();
try
{
    // execute steps...
    transaction.Commit();
}
catch
{
    transaction.Rollback();
    throw;
}
```

---

## 3. Storage Optimization & Integrity Guardrails
1. **Prevent Database Locking**: Ensure all file handles and DB connections are closed before initiating backup or export.
2. **Crash Resiliency**: Never write critical configuration directly to disk without atomic temp-file replacement (`ReplaceFile` / write-then-rename) to prevent corruption on unexpected power loss or crash.
3. **Encryption & Privacy**: Sensitive session tokens and encryption keys must be secured using Windows Data Protection API (DPAPI) or Credential Locker.
