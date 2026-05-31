-- ============================================================
-- Migration 16b: Thêm cột Status vào Showrooms
-- Open | Closed | Maintenance
-- ============================================================
IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'Showrooms' AND COLUMN_NAME = 'Status'
)
BEGIN
    ALTER TABLE Showrooms
        ADD Status NVARCHAR(30) NOT NULL DEFAULT 'Open';

    PRINT 'Column Status added to Showrooms.';
END
ELSE
    PRINT 'Column Status already exists — skipping.';
GO
