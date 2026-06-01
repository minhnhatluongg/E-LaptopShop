-- ============================================================
-- Migration: Add TrackingNumber, CancelReason, EstimatedDelivery
--            columns + performance indexes to Orders table
-- Run once against the database. All statements are idempotent.
-- ============================================================

-- ── 1. New columns ───────────────────────────────────────────

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Orders') AND name = 'TrackingNumber'
)
    ALTER TABLE Orders ADD TrackingNumber NVARCHAR(100) NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Orders') AND name = 'CancelReason'
)
    ALTER TABLE Orders ADD CancelReason NVARCHAR(500) NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Orders') AND name = 'EstimatedDelivery'
)
    ALTER TABLE Orders ADD EstimatedDelivery DATETIME2 NULL;

-- ── 2. Performance indexes ────────────────────────────────────

-- Filter by Status (admin list + user list)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('Orders') AND name = 'IX_Orders_Status'
)
    CREATE NONCLUSTERED INDEX IX_Orders_Status
    ON Orders (Status)
    INCLUDE (OrderDate, TotalAmount, UserId, OrderNumber);

-- User orders sorted by date
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('Orders') AND name = 'IX_Orders_UserId_OrderDate'
)
    CREATE NONCLUSTERED INDEX IX_Orders_UserId_OrderDate
    ON Orders (UserId ASC, OrderDate DESC);

-- Admin list default sort (newest first)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('Orders') AND name = 'IX_Orders_OrderDate'
)
    CREATE NONCLUSTERED INDEX IX_Orders_OrderDate
    ON Orders (OrderDate DESC)
    INCLUDE (Status, UserId, TotalAmount);

-- Search by OrderNumber
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('Orders') AND name = 'IX_Orders_OrderNumber'
)
    CREATE NONCLUSTERED INDEX IX_Orders_OrderNumber
    ON Orders (OrderNumber);

-- Status + UserId composite (my-orders with status filter)
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('Orders') AND name = 'IX_Orders_UserId_Status'
)
    CREATE NONCLUSTERED INDEX IX_Orders_UserId_Status
    ON Orders (UserId, Status)
    INCLUDE (OrderDate, TotalAmount, OrderNumber);

-- OrderItems lookup by OrderId
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID('OrderItems') AND name = 'IX_OrderItems_OrderId'
)
    CREATE NONCLUSTERED INDEX IX_OrderItems_OrderId
    ON OrderItems (OrderId)
    INCLUDE (ProductId, Quantity, UnitPrice, SubTotal);

PRINT 'Migration complete.';
