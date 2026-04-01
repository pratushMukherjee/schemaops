# SchemaOps - Database Automation Toolkit

> A CLI tool for database schema management, SQL generation, schema comparison, and script validation. Built with C# / .NET 8.

SchemaOps automates common database engineering tasks: creating and tracking schema migrations, generating dialect-aware DDL and stored procedures (T-SQL and MySQL), comparing schemas to detect drift, and validating SQL scripts for correctness and safety.

## Architecture

```
┌─────────────────┐
│   CLI Commands   │
│ (System.Command) │
└────────┬────────┘
         │
┌────────▼────────┐     ┌──────────────┐
│    Services      │────>│   Templates  │
│ (Generator,      │     │ (T-SQL/MySQL)│
│  Comparer,       │     └──────────────┘
│  Validator,      │
│  Migrator)       │
└────────┬────────┘
         │
┌────────▼────────┐
│  Metadata DB     │
│  (SQLite)        │
└─────────────────┘
```

**Key layers:**
- **Commands** -- System.CommandLine handlers that parse arguments and delegate to services
- **Services** -- Core business logic (SqlGenerator, MigrationService, SchemaComparer, SqlValidator)
- **Models** -- Data structures for tables, columns, migrations, stored procedures, validation results
- **Database** -- SQLite-backed migration history tracking via MetadataDb

## Supported SQL Dialects

| Feature | T-SQL (SQL Server) | MySQL |
|---|---|---|
| CREATE TABLE | Brackets `[]`, `IDENTITY(1,1)`, `CLUSTERED` | Backticks, `AUTO_INCREMENT`, `ENGINE=InnoDB` |
| Stored Procedures | `@` parameters, `SET NOCOUNT ON`, `GO` | `DELIMITER //`, `IN p_` prefix parameters |
| DROP TABLE | `IF OBJECT_ID(...) IS NOT NULL` | `DROP TABLE IF EXISTS` |
| ALTER COLUMN | `ALTER COLUMN` | `MODIFY COLUMN` |

## Quick Start

```bash
# Build
dotnet build

# Run tests
dotnet test

# Generate T-SQL DDL from a schema file
dotnet run --project src/SchemaOps -- generate table --schema samples/hr_schema.json --dialect tsql

# Generate MySQL DDL
dotnet run --project src/SchemaOps -- generate table --schema samples/hr_schema.json --dialect mysql

# Generate a stored procedure
dotnet run --project src/SchemaOps -- generate sproc --table employees --operation insert --dialect tsql --schema samples/hr_schema.json

# Generate all DDL and stored procedures to a directory
dotnet run --project src/SchemaOps -- generate all --schema samples/hr_schema.json --dialect tsql --output output/

# Compare two schemas
dotnet run --project src/SchemaOps -- compare --source samples/hr_schema.json --target samples/erp_schema.json --dialect tsql

# Validate a SQL script
dotnet run --project src/SchemaOps -- validate --file path/to/script.sql --dialect tsql
```

## CLI Command Reference

### `migrate` -- Schema Migration Management

```bash
# Create a migration from a JSON schema
schemaops migrate create --name create_hr_tables --dialect tsql --schema samples/hr_schema.json

# Apply all pending migrations
schemaops migrate up

# Apply a specific version
schemaops migrate up --version 001

# Rollback a migration
schemaops migrate down --version 001

# View migration status
schemaops migrate status
```

### `generate` -- SQL Code Generation

```bash
# Generate CREATE TABLE statements
schemaops generate table --schema samples/hr_schema.json --dialect tsql --output tables.sql

# Generate a stored procedure (select, insert, update, delete)
schemaops generate sproc --table employees --operation insert --dialect tsql --schema samples/hr_schema.json --output insert_employee.sql

# Generate all DDL and CRUD stored procedures
schemaops generate all --schema samples/hr_schema.json --dialect mysql --output output_dir/
```

### `compare` -- Schema Comparison

```bash
# Compare two schema files and output diff + ALTER statements
schemaops compare --source samples/hr_schema.json --target samples/erp_schema.json --dialect tsql
```

### `validate` -- SQL Script Validation

```bash
# Validate a SQL file for common issues
schemaops validate --file script.sql --dialect tsql
```

Validation checks include:
- Balanced parentheses
- DELETE/UPDATE without WHERE clause (warning)
- DROP TABLE without IF EXISTS (warning)
- INSERT without INTO (error)
- Missing trailing semicolons

## Schema JSON Format

Schema files define tables with columns, primary keys, foreign keys, and indexes:

```json
{
  "tables": [
    {
      "tableName": "employees",
      "schemaName": "dbo",
      "columns": [
        { "name": "id", "dataType": "INT", "isNullable": false, "isIdentity": true, "isPrimaryKey": true },
        { "name": "first_name", "dataType": "NVARCHAR(100)", "isNullable": false },
        { "name": "salary", "dataType": "DECIMAL(10,2)", "isNullable": false }
      ],
      "primaryKeys": ["id"],
      "foreignKeys": [
        { "columnName": "department_id", "referencesTable": "departments", "referencesColumn": "id" }
      ],
      "indexes": ["email", "department_id"]
    }
  ]
}
```

## Sample Walkthrough

1. **Generate T-SQL DDL** from the HR schema:
   ```bash
   dotnet run --project src/SchemaOps -- generate table --schema samples/hr_schema.json --dialect tsql
   ```
   Produces `CREATE TABLE` statements for employees, departments, and payroll with proper constraints.

2. **Generate CRUD stored procedures**:
   ```bash
   dotnet run --project src/SchemaOps -- generate sproc --table employees --operation insert --dialect tsql --schema samples/hr_schema.json
   ```
   Outputs a `usp_InsertEmployees` procedure with parameterized inputs and `SCOPE_IDENTITY()`.

3. **Compare HR and ERP schemas** to find drift:
   ```bash
   dotnet run --project src/SchemaOps -- compare --source samples/hr_schema.json --target samples/erp_schema.json --dialect tsql
   ```
   Reports missing tables, column differences, type mismatches, and generates ALTER statements.

4. **Track migrations** with SQLite:
   ```bash
   dotnet run --project src/SchemaOps -- migrate create --name create_hr_tables --dialect tsql --schema samples/hr_schema.json
   dotnet run --project src/SchemaOps -- migrate status
   dotnet run --project src/SchemaOps -- migrate up
   ```

## Testing

```bash
dotnet test --verbosity normal
```

14 tests covering all four services:
- **MigrationServiceTests** (4): create, apply, rollback, pending filter
- **SqlGeneratorTests** (4): T-SQL DDL, MySQL DDL, T-SQL stored proc, MySQL stored proc
- **SchemaComparerTests** (3): identical schemas, missing tables, column differences
- **SqlValidatorTests** (3): valid SQL, unbalanced parens, DELETE without WHERE

## Tech Stack

- **.NET 8** (C# 12)
- **System.CommandLine** -- CLI argument parsing
- **Microsoft.Data.Sqlite** -- Local SQLite metadata database
- **System.Text.Json** -- Schema file deserialization
- **xUnit + FluentAssertions** -- Testing
