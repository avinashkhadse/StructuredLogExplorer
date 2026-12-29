# StructuredLogExplorer

A .NET 8 log search web application and core library (`StructuredLogExplorer.Core` and `StructuredLogExplorer.Web`) for scanning `.txt` and `.log` files using parallel file processing, `IAsyncEnumerable` streaming, and `CancellationToken` support.

## Actual Components & Endpoints
- `StructuredLogExplorer.Core`: `ILogSearchService`, `LogSearchService`, `LogSearchOptions`, `LogSearchRequest`, `LogSearchResult`, `LogSearchProgress`, `MatchedLogLine`, `SkippedFileInfo`.
- `StructuredLogExplorer.Web`:
  - `LogSearchController`: `POST /api/logsearch/search` and `GET /api/logsearch/stream` (Server-Sent Events).
  - `HomeController`: `GET /` (MVC UI).

## Tech Stack
- .NET 8 (`net8.0`)
- ASP.NET Core MVC / Web API
- `Microsoft.Extensions.Options` (`10.0.12`)

## How to Use
1. Copy `src/StructuredLogExplorer.Web/appsettings.Example.json` to `src/StructuredLogExplorer.Web/appsettings.json` if needed.
2. **Visual Studio**: Open `StructuredLogExplorer.sln` and select **Multiple startup projects** (not a single startup project) so the web host and dependencies start properly.
3. **CLI**:
```bash
dotnet restore StructuredLogExplorer.sln
dotnet build StructuredLogExplorer.sln --no-restore
dotnet run --project src/StructuredLogExplorer.Web/StructuredLogExplorer.Web.csproj
```

## When Not to Use
- Intended for sanitized demo/local log folders only; do not point it at live production log shares or directories containing sensitive credentials.

## Sanitized Demo Notice
This is a sanitized portfolio copy. `bin/`, `obj/`, and `tests/` were excluded.
