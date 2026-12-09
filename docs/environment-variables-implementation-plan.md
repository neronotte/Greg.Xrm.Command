# Environment Variables Commands Implementation Plan

## Scope

Add PACX commands under `envvar` to list, retrieve, create, update, and delete Dataverse environment variable definitions; get, set, and clear current values; and emit one variable's JSON settings entry. Creating or updating a definition adds that definition to the supplied unmanaged solution, or the configured default solution. Setting a current value does not add it to a solution.

Supported initial types: String, Number, Boolean, and JSON. Data Source and Secret require additional configuration beyond this command set and are out of scope for this implementation.

## Steps

- [x] ✅ Add definition/value models, repository contract and implementation, and IoC registration; test query and record mapping behavior.
- [x] ✅ Implement list/get/create/update/delete commands and executors, including solution resolution and adding definition component type 380; add parser and executor unit tests for every command.
- [x] ✅ Implement value get/set/clear commands and executors; create or update the single current value (Dataverse enforces one value per definition), avoid adding value component type 381 to solutions, and add parser and executor unit tests.
- [x] ✅ Implement settings JSON output for one schema name in PAC extended and Deployment formats; add parser and executor/serialization unit tests, including escaping, localization metadata, and absent values.
- [x] ✅ Run focused tests, the complete Core.TestSuite, and build; resolve regressions and update this plan's step statuses.

## Verification

- Focused environment-variable tests: 36 passed.
- Full Core.TestSuite: 1599 passed.
- `dotnet build Greg.Xrm.Command.sln --no-restore`: passed.

## JSON Contract

- `Pac` format emits the single extended object: `SchemaName`, `Value`, `DefaultValue`, `Name`, `TypeId`, and `IsRequired`.
- `Deployment` format emits the documented deployment-settings object: `SchemaName` and `Value`.
- `Value` is empty unless supplied as an explicit target value; `DefaultValue` always reflects the definition in `Pac` format.
- Values are serialized as JSON strings and must be escaped by the JSON serializer, not assembled by string concatenation.