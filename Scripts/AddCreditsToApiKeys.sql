-- Add missing Credits column to ApiKeys table (MariaDB/MySQL)
-- Safe default: 0 credits; NOT NULL to match EF model expectations

ALTER TABLE `ApiKeys`
  ADD COLUMN `Credits` INT NOT NULL DEFAULT 0 AFTER `IsActive`;

-- Optional: backfill credits for existing active keys (adjust as needed)
-- UPDATE `ApiKeys` SET `Credits` = 0 WHERE `Credits` IS NULL;

-- Verify
SELECT `Id`, `Key`, `IsActive`, `Credits` FROM `ApiKeys` ORDER BY `CreatedAt` DESC LIMIT 5;