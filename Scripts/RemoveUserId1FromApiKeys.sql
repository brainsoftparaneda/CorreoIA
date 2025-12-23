-- Script para eliminar la columna UserId1 de la tabla ApiKeys
-- Esta columna fue creada incorrectamente por una migración anterior

-- Eliminar foreign key si existe
ALTER TABLE `ApiKeys` 
DROP FOREIGN KEY IF EXISTS `FK_ApiKeys_Users_UserId1`;

-- Eliminar índice si existe
DROP INDEX IF EXISTS `IX_ApiKeys_UserId1` ON `ApiKeys`;

-- Eliminar la columna UserId1
ALTER TABLE `ApiKeys` 
DROP COLUMN IF EXISTS `UserId1`;

