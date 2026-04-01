using System.CommandLine;
using SchemaOps.Commands;

var rootCommand = new RootCommand("SchemaOps - Database Automation Toolkit for schema migrations, SQL generation, comparison, and validation");

rootCommand.AddCommand(MigrateCommand.Build());
rootCommand.AddCommand(GenerateCommand.Build());
rootCommand.AddCommand(CompareCommand.Build());
rootCommand.AddCommand(ValidateCommand.Build());

return await rootCommand.InvokeAsync(args);
