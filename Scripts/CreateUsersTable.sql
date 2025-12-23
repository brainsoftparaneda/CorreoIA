-- Script para crear la tabla Users si no existe
CREATE TABLE IF NOT EXISTS `Users` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Email` VARCHAR(255) CHARACTER SET utf8mb4 NOT NULL,
    `PasswordHash` VARCHAR(500) CHARACTER SET utf8mb4 NOT NULL,
    `Name` VARCHAR(255) CHARACTER SET utf8mb4 NULL,
    `PlanType` VARCHAR(50) CHARACTER SET utf8mb4 NULL DEFAULT 'free',
    `IsEmailVerified` TINYINT(1) NOT NULL DEFAULT 0,
    `EmailVerificationToken` VARCHAR(500) CHARACTER SET utf8mb4 NULL,
    `EmailVerificationTokenExpiresAt` DATETIME(6) NULL,
    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
    `CreatedAt` DATETIME(6) NOT NULL,
    `UpdatedAt` DATETIME(6) NOT NULL,
    `LastLoginAt` DATETIME(6) NULL,
    `PasswordResetToken` VARCHAR(500) CHARACTER SET utf8mb4 NULL,
    `PasswordResetTokenExpiresAt` DATETIME(6) NULL,
    PRIMARY KEY (`Id`),
    UNIQUE INDEX `IX_Users_Email` (`Email`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

