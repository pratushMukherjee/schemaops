-- T-SQL CREATE TABLE Template
-- Usage: Replace {{SCHEMA}}, {{TABLE}}, {{COLUMNS}}, {{CONSTRAINTS}}

CREATE TABLE [{{SCHEMA}}].[{{TABLE}}] (
    {{COLUMNS}}
    {{CONSTRAINTS}}
);

-- Optional indexes
{{INDEXES}}
