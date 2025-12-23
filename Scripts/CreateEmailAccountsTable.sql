-- Script para crear la tabla EmailAccounts en MariaDB
-- Ejecutar este script directamente en la base de datos

CREATE TABLE IF NOT EXISTS `EmailAccounts` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `ApiKeyId` INT NOT NULL,
    `Email` VARCHAR(255) NOT NULL,
    `Provider` VARCHAR(50) NOT NULL,
    `ProviderName` VARCHAR(100) NULL,
    `AccessToken` TEXT NOT NULL,
    `RefreshToken` VARCHAR(500) NULL,
    `TokenExpiresAt` DATETIME NULL,
    `IsActive` TINYINT(1) NOT NULL DEFAULT 0,
    `CreatedAt` DATETIME NOT NULL,
    `LastUsedAt` DATETIME NULL,
    `UpdatedAt` DATETIME NOT NULL,
    `DisplayName` VARCHAR(255) NULL,
    `Icon` VARCHAR(100) NULL,
    `Color` VARCHAR(50) NULL,
    PRIMARY KEY (`Id`),
    INDEX `IX_EmailAccounts_ApiKeyId` (`ApiKeyId`),
    UNIQUE INDEX `IX_EmailAccounts_ApiKeyId_Email_Provider` (`ApiKeyId`, `Email`, `Provider`),
    CONSTRAINT `FK_EmailAccounts_ApiKeys_ApiKeyId` 
        FOREIGN KEY (`ApiKeyId`) 
        REFERENCES `ApiKeys` (`Id`) 
        ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

