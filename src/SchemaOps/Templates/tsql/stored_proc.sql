-- T-SQL Stored Procedure Template
-- Usage: Replace {{SCHEMA}}, {{PROC_NAME}}, {{PARAMETERS}}, {{BODY}}

CREATE PROCEDURE [{{SCHEMA}}].[{{PROC_NAME}}]
    {{PARAMETERS}}
AS
BEGIN
    SET NOCOUNT ON;

    {{BODY}}
END;
GO
