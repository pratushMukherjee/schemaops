# SchemaOps - Project Plan

## Goals

SchemaOps is a portfolio project demonstrating database automation skills relevant to the Leidos Digital Modernization sector. It showcases proficiency in:

- **T-SQL and MySQL** dialect-aware SQL generation (DDL, stored procedures)
- **Schema migration** tracking and management
- **Database scripting** automation to reduce manual effort
- **Software engineering** practices (clean architecture, testing, CLI design)

## Technical Decisions

### Why C# / .NET 8
- Enterprise-standard language used extensively at Leidos
- Strong type system reduces runtime errors in generated SQL
- System.CommandLine provides a professional CLI experience
- Cross-platform support via .NET 8

### Why SQLite for Metadata
- Zero-configuration local database for migration tracking
- No external database server required to run the tool
- Microsoft.Data.Sqlite integrates cleanly with .NET

### Why Dual-Dialect Support (T-SQL + MySQL)
- Demonstrates understanding of SQL dialect differences
- T-SQL is the primary dialect in Leidos SQL Server environments
- MySQL support shows breadth and adaptability
- Dialect-specific patterns: bracket vs backtick quoting, IDENTITY vs AUTO_INCREMENT, SET NOCOUNT ON vs DELIMITER

### Why JSON Schema Files
- Human-readable, version-controllable schema definitions
- Easy to diff in source control
- Decouples schema definition from any specific database connection
- System.Text.Json provides fast, allocation-efficient parsing

## Implementation Approach

### Layer Architecture
1. **Models** -- Pure data classes with no behavior, serializable to/from JSON
2. **Services** -- Business logic isolated from CLI concerns, fully testable
3. **Commands** -- Thin CLI handlers that wire arguments to service calls
4. **Database** -- SQLite access encapsulated in MetadataDb

### SQL Generation Strategy
- String-based generation using StringBuilder for performance
- Dialect-specific methods (GenerateCreateTableTsql, GenerateCreateTableMysql) rather than a shared template with conditionals
- Each stored procedure operation (SELECT, INSERT, UPDATE, DELETE) has its own body generator
- NVARCHAR types automatically converted to VARCHAR for MySQL

### Migration Tracking
- Sequential version numbers (001, 002, 003)
- Both UP and DOWN SQL stored in metadata DB
- Status transitions: pending -> applied -> rolled_back
- DOWN SQL drops tables in reverse dependency order

### Validation Approach
- Lightweight static analysis (no SQL parser dependency)
- Handles string literals and comments to avoid false positives
- Categorizes findings as errors (block execution) or warnings (informational)
- Checks: balanced parentheses, dangerous DML patterns, keyword correctness

## Project Structure

```
schemaops/
├── src/SchemaOps/          # Main application
│   ├── Commands/           # CLI command handlers
│   ├── Services/           # Core business logic
│   ├── Models/             # Data structures
│   ├── Database/           # SQLite operations
│   └── Templates/          # SQL template files
├── tests/SchemaOps.Tests/  # xUnit test suite (14 tests)
└── samples/                # Example schema JSON files
```

## Key Features Demonstrated

1. **Schema Migrations** -- Create, apply, rollback, and track database migrations with version control
2. **SQL Code Generation** -- Produce syntactically valid T-SQL and MySQL DDL and stored procedures from JSON schemas
3. **Schema Comparison** -- Detect drift between two schemas and generate reconciliation ALTER statements
4. **SQL Validation** -- Static analysis of SQL scripts for common errors and dangerous patterns
5. **CLI Design** -- Professional command-line interface with subcommands, options, and help text
