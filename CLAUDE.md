## Project notes

### Purpose
- ZRDSTATS: ZRD's statistics and risk toolkit. First module: fault tree analysis (`zrdstats ft`). Open-source alternative to the fault tree part of tools like Isograph Reliability Workbench.
- More modules come later as CLI subcommands and namespaces in Core.

### Architecture
- `src/ZRDSTATS.Core`: .NET 8 library, no dependencies. Version in csproj.
- `src/ZRDSTATS.Cli`: console app `zrdstats`; argument parsing and file output only, no analysis logic.
- `ZRDSTATS.slnx`: solution.

### Fault tree (`Core/FaultTree`)
- `Model.cs`: BasicEvent, Gate (AND, OR, ATLEAST k-of-n), FaultTreeModel. Names case-insensitive.
- `ModelParser.cs`: `.ft` text format. `NAME = OR(A, B)`, `NAME = ATLEAST(2, A, B, C)`, `NAME p=0.05 "description"`, `#` comments. First gate = top event. Checks undefined names, duplicates, loops; unreachable names become warnings.
- `CutSets.cs`: minimal cut sets, bottom-up expansion with minimization after each gate. Optional max order (truncation).
- `Bdd.cs`: reduced ordered BDD built from the cut sets; exact probability (independent events). Variable order = event order in the file.
- `Quantify.cs`: runs everything. P(top) three ways: rare-event (sum), MCUB, exact (BDD). Importance: Fussell-Vesely, Birnbaum, RAW, RRW, all from the BDD with the event set to 1 or 0.
- `Report.cs`: text report; CSV `<model>_cutsets.csv`, `<model>_importance.csv`.

### Decisions
- Coherent trees only (no NOT gates).
- Basic events are independent; no common-cause model yet.

### Planned / open
- Open-PSA MEF XML input (SCRAM/XFTA interchange).
- Event trees; Monte Carlo uncertainty on event probabilities; SVG tree drawing.
- Direct BDD build from the gate tree (faster for big trees than going through cut sets).
