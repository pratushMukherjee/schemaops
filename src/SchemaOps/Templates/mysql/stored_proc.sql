-- MySQL Stored Procedure Template
-- Usage: Replace {{PROC_NAME}}, {{PARAMETERS}}, {{BODY}}

DELIMITER //
CREATE PROCEDURE `{{PROC_NAME}}` (
    {{PARAMETERS}}
)
BEGIN
    {{BODY}}
END //
DELIMITER ;
