# SchemaOps - Database Automation Toolkit

## Quick Start
dotnet build
dotnet run --project src/SchemaOps -- generate table --schema samples/hr_schema.json --dialect tsql

## Run Tests
dotnet test

## CLI Commands
- migrate create/up/down/status
- generate table/sproc/all
- compare --source --target
- validate --file --dialect
