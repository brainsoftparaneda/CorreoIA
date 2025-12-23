-- Script para agregar la columna UserId a ApiKeys si no existe
-- Esto corrige el error: Unknown column 'a.UserId' in 'WHERE'

-- Verificar y agregar columna UserId si no existe
SET @dbname = DATABASE();
SET @tablename = "ApiKeys";
SET @columnname = "UserId";
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
    WHERE
      (TABLE_SCHEMA = @dbname)
      AND (TABLE_NAME = @tablename)
      AND (COLUMN_NAME = @columnname)
  ) > 0,
  "SELECT 'Column already exists.'",
  CONCAT("ALTER TABLE `", @tablename, "` ADD COLUMN `", @columnname, "` INT NULL AFTER `CustomerId`;")
));
PREPARE alterIfNotExists FROM @preparedStatement;
EXECUTE alterIfNotExists;
DEALLOCATE PREPARE alterIfNotExists;

-- Crear índice si no existe
CREATE INDEX IF NOT EXISTS `IX_ApiKeys_UserId` ON `ApiKeys` (`UserId`);

-- Agregar foreign key si no existe (después de crear la tabla Users)
-- Nota: Ejecutar esto después de crear la tabla Users
-- ALTER TABLE `ApiKeys` 
-- ADD CONSTRAINT `FK_ApiKeys_Users_UserId` 
-- FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) 
-- ON DELETE SET NULL;

