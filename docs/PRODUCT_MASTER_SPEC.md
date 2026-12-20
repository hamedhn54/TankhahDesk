# TankhahDesk — Master Product & Engineering Prompt

## Mission
Build TankhahDesk as a complete, polished Windows desktop application for one petty-cash custodian to manage the custodian's dedicated bank account, company deposits, petty-cash numbers, expenses, administrative statements, attachments, reports, and official exports. This is a personal operational ledger, not a replacement for the company's accounting system.

## Technology and operating model
- C# 14 / .NET 10 / WPF; SQLite local database; EF Core 10.
- Windows x64, offline-first, single-user, no cloud dependency, no account system.
- Layered solution: App (WPF presentation), Core (domain/accounting rules), Infrastructure (SQLite, migrations, files, exports), Tests.
- Persian RTL throughout; Jalali dates in all user-facing screens; internal timestamps may use UTC.
- All money is integer Rial (Int64). Never use floating point for money.
- Framework-dependent Windows publish. Require .NET 10 Desktop Runtime; keep ZIP lean.
- Never commit actual financial records, database, attachments, backups, credentials, or personal transaction details to the public repository.

## Design direction
Create an original, cohesive, premium desktop product—not a recolored clone of MoadianDesk. Use a purposeful visual language: layered workspaces, compact but breathable navigation, refined typography, custom vector iconography, subtle depth, elevation, gradients used sparingly, clear hierarchy, restrained motion, polished empty/loading/error states, and a consistent component system. Avoid excessive glass effects, gratuitous 3D, noisy gradients, or oversized cards. Support resizing and high-DPI screens. Keep common tasks one or two actions away. Provide contextual page headers, command bars, breadcrumbs, quick actions, keyboard navigation, validation, confirmations, and undo/recovery affordances where applicable.

## Core financial model
Maintain three distinct concepts: (1) Bank balance: actual cash/bank ledger balance. (2) Petty-cash allocated balance: amount allocated to a petty-cash number, including carry-forward. (3) Administrative settlement state: status of the submitted statement; this never changes bank balance.
Bank balance = configured opening bank balance + active company deposits - active expenses (expense amount + bank fee). Every create/edit/restore/delete operation must update the derived balance consistently. Do not duplicate balances in mutable fields when they can be derived. Use checked integer arithmetic and reject negative/invalid amounts as appropriate.

## Expenses
- One-step entry; on save, deduct expense amount plus bank fee from bank balance.
- Fields: automatic active petty-cash number, Jalali date, category, formal description, amount Rial, bank fee Rial, bank tracking code, multiple optional attachments.
- Optional private metadata: related people (multiple names), private note, searchable keywords. Private metadata must never enter official Excel/PDF export DTOs or output.
- Editing recalculates the financial effect; soft deletion reverses it; restoring reapplies it.
- Soft-deleted records stay in a recycle bin for 60 days. Support restore one-by-one; permanent delete single/multiple/all with explicit confirmation; eligible records may be purged after 60 days.
- Attachments: JPG, PNG, PDF; multiple per expense; open/view, replace/remove; stored locally and included in backup.
- Categories: initial defaults plus add, rename, deactivate unused categories. Category field is optional unless product validation later establishes otherwise.
- Search formal description, related people, private notes, keywords, amount, date, petty-cash number, and category.

## Company deposits
- Required date and amount; optional tracking number, description, associated petty-cash number, receipt image/PDF.
- Add immediately to bank balance; edit recalculates; soft delete reverses; recycle bin, restore, permanent delete and 60-day cleanup same as expenses.
- Deposit attachments are stored locally.

## Petty-cash numbers
- Only one active number at a time.
- New expenses automatically use the current active number.
- Creating a new number closes the previous one and transfers its remaining allocated balance as internal carry-forward/opening amount.
- Carry-forward is not a bank transaction and must not change bank balance.
- Historical petty-cash numbers remain immutable except administrative status/notes.
- Petty-cash form: required number, start date, description, automatically calculated carry-forward.
- Closing/settlement is administrative only; money is not returned to the company and bank balance remains unchanged.

## Statement / administrative workflow
Statuses: آماده ارائه، ارائه‌شده به واحد مالی، تأییدشده، دارای ایراد و نیازمند اصلاح. Store finance feedback / issue description. Status changes do not affect bank balance.

## Official statement export
- The user's attached workbook tankhah 1405(1).xlsx is the authoritative template.
- Preserve the statement's structure exactly: sheet layout, column order, titles, merged cells, formulas, number/date formats, signature area, print area, paper size, margins, orientation, scaling and page layout. Do not redesign or simplify the statement.
- Export by petty-cash number only; do not introduce date-range or subset selection for the official statement.
- Excel and PDF must derive from the same official export data model.
- Never include private metadata (related people, private note, private keywords) in official output.
- Do not commit the user's original workbook or real financial data to the public repository. If a sanitized template is embedded, preserve styles/layout while removing all personal transaction data.
- Any unsupported or imperfect PDF conversion must be reported honestly; do not claim exactness unless verified.

## Dashboard
Show current bank balance, total company deposits, total expenses, total bank fees, active petty-cash allocated balance, recent transactions, expense-by-category visualization, and active statement status. Do not show number of expenses.

## Reports
- Bank account transactions over a selected date range.
- Expenses by category, related person, and petty-cash number.
- Bank fees.
- Company deposits.
- Reports support date filters and Excel export.

## Search and filtering
Global search spans formal description, related people, private note, keywords, amount, date, petty-cash number, and category. Separate filters for deposits and expenses. Results should open the source record.

## Backup, restore, and data safety
- Local backup/restore must include SQLite database and attachments; validate before replacing current data.
- No silent destructive actions. Confirm permanent deletion and restore/backup operations.
- Preserve auditability of soft-deleted items and status history where practical.
- Store application data under the user's local application-data directory, not beside the executable.
- Use database migrations and safe startup migration handling.

## Quality gates
- Unit tests for every financial rule, carry-forward, soft delete/restore, settlement invariance, export privacy, date conversion and repository persistence.
- Integration tests for SQLite CRUD and attachment lifecycle.
- Windows GitHub Actions: restore, test, publish framework-dependent win-x64, zip artifact.
- Inspect actual CI logs and artifact. Never claim a Windows build succeeded unless the workflow reports success and the artifact exists.
- Keep the PR unmerged until the user downloads, tests, and explicitly approves.

## Approved change set — petty-cash history and period visibility (2026-12-20)
- The active expense-management screen is scoped to the currently active petty-cash number only. Its displayed row counter and SortOrder sequence restart from 1 for each petty-cash number.
- Closed petty-cash numbers are accessed from the Petty Cash Periods table by double-clicking a period. The period detail is read-only by default.
- Adding or editing an expense in a closed period requires a separate explicit action and a confirmation dialog. There is no direct quick-entry route into a closed period.
- Changes made through the closed-period correction route are written to an ExpenseChangeLogs audit table with timestamp, action, and before/after snapshots. When the period's statement status is already approved, show a reconciliation warning while preserving that administrative status.
- After an expense correction in a closed period, recalculate the closing balance and propagate the resulting carry-forward through every subsequent period in numeric petty-cash-number order. The bank balance remains derived from the global bank ledger and therefore reflects the corrected expense without creating a fictitious bank transfer.
- The periods table is sorted by petty-cash number ascending and displays opening/carry-forward balance, deposits assigned to that period, total expenses inclusive of bank fees, closing balance, and status.
- Double-clicking a period opens its expense list. That detail screen provides official Excel and PDF exports using the existing statement template.
- The right navigation card shows the actual bank balance (same derived value as the dashboard's bank liquidity figure) and the active petty-cash number; the allocated petty-cash balance is no longer shown in that card.


## Approved change set — dashboard, expense-period selection and opening balance (2026-12-20)
- The navigation and page title for the overview screen are named «داشبورد».
- Remove the active petty-cash allocated-balance metric card from the dashboard; retain the bank balance and other dashboard metrics.
- Expense management provides a petty-cash-number selector. Selecting a closed period opens its controlled, read-only archive route; corrections remain explicit and audited.
- The petty-cash periods table uses correctly spaced Persian column captions and includes a dedicated «لیست هزینه‌ها» action rather than relying on double-click discoverability.
- Allow deletion of a petty-cash period only when it has no active expenses or deposits; deletion must preserve period carry-forward continuity and maintain a single active period.
- Make the opening bank balance visible and editable from the petty-cash periods screen. Updating it also updates the first period's carried-forward balance and recalculates subsequent carry-forwards; it is not a company deposit or a fictitious bank transaction.
- When creating the first petty-cash period, prompt for the opening bank balance and initialize both the bank opening balance and first-period carry-forward.
