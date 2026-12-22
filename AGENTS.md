# AGENTS.md

Notes for anyone, human or AI agent, changing this code. `README.md` covers what the program does; this file covers
how the code is put together and the rules that keep it working.

## What this is

A viewer for HIPAA X12 EDI files in C# on .NET 10 and Avalonia 12. It has one tab per transaction: 820, 834, 835,
270, 271, 837, 276, 277 and 999. Each tab shows the file's header (envelope, ST, and everything before the first
loop), its loops, and its trailer (SE, GE, IEA), plus the elements of the segment under the caret. It runs on
Windows, macOS and Linux. De-identify saves a copy of a file with people's names, identifiers, addresses and dates
replaced. Started with `--mcp` it is an MCP server instead, with no window, so AI agents can read the same files
(de-identified as they are read, with `--deidentify`). The original Windows Forms program is in `legacy/` and is no longer built.

## Commands

```bash
dotnet build X12Explorer.slnx
dotnet test X12Explorer.slnx
dotnet run --project src/X12Explorer [file]
dotnet run --project src/X12Explorer -- --mcp --root FOLDER [--deidentify]   # the MCP server on stdio
dotnet run --project src/X12Explorer -- --deidentify INPUT OUTPUT             # de-identified copies, file or folder
X12_SHOTS=/tmp/shots dotnet test X12Explorer.slnx    # also saves pictures of the window, headless
```

## Layout

- `Directory.Build.props`: net10.0, nullable, warnings as errors, for everything under `src/` and `tests/`.
  `legacy/` has its own empty one so the old project is left alone.
- `src/X12Explorer.Core/`: reading files, with no Avalonia code.
  - `Delimiters.cs`: the segment terminator and the element and component separators. `Detect` reads them from
    the ISA segment by counting separators, so ISA fields that weren't padded still read. Without an ISA it
    falls back to `~ * :`.
  - `Segment.cs`: a segment's text, its elements (`[1]` is the first after the ID) and its position in the file.
  - `X12File.cs`:
    - `X12File.Parse` splits the text into segments and groups them into `Transaction`s.
    - Each transaction keeps its ISA and GS, the GE and IEA that close them, and any stray segments before its
      ST (`Before`).
    - `Transaction.SplitAt(loopStart, closing)` gives the header segments, the loops and any closing segments.
  - `Views.cs`: the text of the three boxes for one transaction or several, a loop per line or a segment per line.
  - `Elements.cs`: the segment under a caret in a box's text, and its elements listed as `CLP01 value`.
  - `TransactionKind.cs`: the nine tabs. Each has its ST01 code, its name, its loop-start segment, and whether it
    starts with a segment per line. A kind can also name a closing segment (the 999's `AK9`) that ends the loops
    and goes to the trailer. `Codes` lists the codes for messages.
  - `Checks.cs`: the envelope's bookkeeping (SE, GE and IEA counts and control numbers), as `Problem`s.
  - `Deidentifier.cs`: replaces people's names, identifiers, addresses, dates, contact numbers and notes. It
    rewrites segments in place in the original text, so the layout survives. Stand-ins come from an HMAC with the
    instance's key, so one instance gives the same stand-in for the same value in every file. The `Pass` class
    tracks where in a file it is (the transaction, the HL level, whether the last NM1 was a person).
  - `DeidentifyCommand.cs`: `--deidentify INPUT OUTPUT`, for a file or a folder.
  - `Desktop/DesktopEntry.cs`: the Linux desktop entry `install-desktop` writes (tested in `DesktopEntryTests`).
- `src/X12Explorer.Mcp/`: the MCP server, on the official C# SDK (`ModelContextProtocol.Core`), with no Avalonia.
  - `X12Server.cs`: the server's instructions and options. `McpCommandLine` parses `--mcp [--root FOLDER]` and
    serves on the streams it is given (stdio from `Program.Main`, pipes in the tests).
  - `X12Tools.cs`: the seven tools, read by reflection from their `[McpServerTool]` attributes. Parameter names
    are snake_case because they are the JSON names agents see.
  - `Summaries.cs`: `summarize`, one reader per transaction type.
  - `Codes.cs`: the meanings of the code lists the summaries report.
  - `Workspace.cs`: the folder files are read from. `Resolve` refuses anything outside it. With a
    `Deidentifier` (`--deidentify`), `Load` de-identifies each file before parsing it.
- `src/X12Explorer/`: the window, built in code with no XAML.
  - `MainWindow.cs`:
    - The tool bar (Open, text size), the tabs and the status line.
    - `Open(path)` sends a file to the tab its ST01 names.
    - Drag and drop, and the Ctrl+O, Ctrl+= and Ctrl+− keys.
  - `TransactionPage.cs`: one tab. It holds the file name, the transaction choice, the "One segment per line"
    tick box, the three boxes with splitters, and the element strip.
  - `Look.cs`: colours, the monospace font, and the text-size limits.
  - `Program.cs`: `--version`, `install-desktop`/`uninstall-desktop` (Linux), `--deidentify` and `--mcp`, else the window.
  - `Assets/`: the app icon and `make-icons.sh`.
- `tests/X12Explorer.Tests/`: xUnit v3.
  - `ParserTests` covers delimiters, splitting, transactions, views and elements.
  - `WindowTests` drives the window on Avalonia.Headless.
  - `DeidentifierTests` checks what is replaced and what isn't, the stand-ins matching across files, the dates,
    the layout, and the command line.
  - `McpTests` drives the server through an MCP client over in-memory pipes, on copies of the samples in a temp
    folder, and once starts the real program with `--mcp`.
  - `Samples/*.edi`: made-up files, one per transaction.
- `Screenshots/`: the README's pictures, from `X12_SHOTS`: one per sample, named after it, plus `claim-837-second.png`.

## Rules that keep it working

- **Core stays free of Avalonia.** Parsing and the box text belong in `X12Explorer.Core`, where `ParserTests` can
  check them without a window. The window only puts text in boxes.
- **Never assume `~` and `*`.** Take delimiters from `X12File.Delimiters`. Line breaks around segments are not
  data. A bare line feed ends a segment too, because some senders write files that way.
- **Show every transaction.** The old program showed only the first `ST` of an 820. Here every transaction is
  read, and the tab's list chooses between them.
- **Adding a transaction type** means:
  - a `TransactionKind` in `All`, which gives it a tab and puts it in the window's messages automatically (with
    nine tabs the bar is full at the default width, so keep names short);
  - a made-up sample in `tests/X12Explorer.Tests/Samples`;
  - a row in `ParserTests.Reads_each_sample` and in `WindowTests.Each_sample_opens_on_its_own_tab`, the latter
    naming a segment to put the caret on, so the picture shows its elements;
  - a row in the README's table and a section under "Transaction types", with the picture of its tab copied from
    `X12_SHOTS` into `Screenshots/` under the sample's name;
  - a reader in `Summaries.Of` if `summarize` should know its layout (otherwise it lists the HL hierarchy for the
    270 and 276, or the segment counts for anything else).
- **The MCP server only reads.** Every tool is marked read-only, and file paths go through `Workspace.Resolve`. A
  tool that writes, or reads outside the folder, would change what the README promises.
- **Only MCP on stdout.** In `--mcp` mode stdout carries the protocol. Messages for a person go to stderr.
- **Numbers count from 1.** Segment, transaction and loop numbers in tool results and arguments count from 1, as
  a person reading the file would. `Segment.Index` counts from 0, so add 1 on the way out.
- **New tools and summaries** need a test in `McpTests` and a line in the README's tool table.
- **De-identifying never changes the structure.** Same segments, same element counts, same envelope, same
  amounts and codes. `DeidentifierTests` checks this on every sample. Replace values in place; don't drop or add
  segments, and keep stand-ins the shape of what they replace.
- **De-identifying never writes over a file.** Neither the window nor `--deidentify` saves over the original or an
  existing file.
- **A new place for identifiers** (a segment or qualifier a transaction uses for a person) goes in `Deidentifier`,
  with a test and a row in the README's table if it's a new kind.
- **No real files in the repository.** Real X12 files carry personal health information. Samples must use made-up
  names, member IDs and amounts.
- **The icon** is drawn in `src/X12Explorer/Assets/AppIcon.svg` (and `AppIcon-small.svg`, on a pixel grid for 16
  to 24 px). `Assets/make-icons.sh` renders them into `AppIcon.ico` (the .exe's `ApplicationIcon`, and the window's
  `Icon`), `AppIcon.png` (embedded, for `install-desktop`) and `AppIcon.icns`; commit what it writes. A new window
  needs the same `Icon` as `MainWindow`. On macOS the build (`build.yml`, on a `macos-15` runner; the rest on Linux)
  puts the program in `X12Explorer.app` with `AppIcon.icns` and `packaging/macos/Info.plist`, then signs the bundle
  ad hoc. The desktop entry's `StartupWMClass` is the assembly name, `X12Explorer`: keep them the same.
- **One self-extracting file.** Publish with `PublishSingleFile`, self-contained, and both
  `IncludeNativeLibrariesForSelfExtract` and `IncludeAllContentForSelfExtract` (keep the second though the SDK warns).
- **`--version` starts nothing.** It prints `X12Explorer <version>` and exits; CI runs it on the Linux x64 and macOS
  arm64 builds. The version is in `Directory.Build.props`.
- **`legacy/` is for reference.** Don't change it; port the behaviour into `src/` instead.

## Making a change

- Run `dotnet test` after any change.
- After a layout change, run with `X12_SHOTS` and look at the pictures. Refresh `Screenshots/` when they change.
- Pushes to the default branch (`master`) publish builds to the rolling `latest` release; a `v*` tag makes a proper
  release, whose notes start with `packaging/release-install.md` (keep it in step with the README's Download section).
