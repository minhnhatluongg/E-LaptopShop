-- ============================================================
-- Migration 15: WarrantyCertificates
-- Sinh tự động khi đơn hàng chuyển sang Delivered.
-- Một OrderItem → một WarrantyCertificate.
-- ============================================================

IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
    WHERE TABLE_NAME = 'WarrantyCertificates'
)
BEGIN
    CREATE TABLE WarrantyCertificates (
        Id              INT             NOT NULL IDENTITY(1,1),
        WarrantyCode    NVARCHAR(50)    NOT NULL,   -- WR-{yyyy}-{6 digits}
        OrderId         INT             NOT NULL,
        OrderItemId     INT             NOT NULL,
        ProductId       INT             NOT NULL,
        UserId          INT             NULL,
        SerialNumber    NVARCHAR(100)   NULL,
        ProductName     NVARCHAR(255)   NOT NULL,
        PurchaseDate    DATETIME        NOT NULL,
        WarrantyMonths  INT             NOT NULL    DEFAULT 24,
        StartDate       DATETIME        NOT NULL,
        EndDate         DATETIME        NOT NULL,
        Status          NVARCHAR(50)    NOT NULL    DEFAULT 'Active',  -- Active | Expired | Voided
        Notes           NVARCHAR(500)   NULL,
        CreatedAt       DATETIME        NOT NULL    DEFAULT GETDATE(),

        CONSTRAINT PK_WarrantyCertificates         PRIMARY KEY (Id),
        CONSTRAINT UQ_Warranty_Code                UNIQUE      (WarrantyCode),
        CONSTRAINT UQ_Warranty_OrderItemId         UNIQUE      (OrderItemId),   -- 1 item = 1 phiếu
        CONSTRAINT FK_Warranty_Orders              FOREIGN KEY (OrderId)     REFERENCES Orders(Id)     ON DELETE NO ACTION,
        CONSTRAINT FK_Warranty_OrderItems          FOREIGN KEY (OrderItemId) REFERENCES OrderItems(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_Warranty_Products            FOREIGN KEY (ProductId)   REFERENCES Products(Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_Warranty_Users               FOREIGN KEY (UserId)      REFERENCES Users(Id)      ON DELETE SET NULL
    );

    -- Index tra cứu theo SerialNumber (không unique vì có thể null nhiều row)
    CREATE INDEX IX_Warranty_SerialNumber
        ON WarrantyCertificates (SerialNumber)
        WHERE SerialNumber IS NOT NULL;

    -- Index list theo OrderId
    CREATE INDEX IX_Warranty_OrderId
        ON WarrantyCertificates (OrderId);

    -- Index list theo UserId (trang tài khoản)
    CREATE INDEX IX_Warranty_UserId
        ON WarrantyCertificates (UserId)
        WHERE UserId IS NOT NULL;

    PRINT 'Table WarrantyCertificates created.';
END
ELSE
BEGIN
    PRINT 'Table WarrantyCertificates already exists — skipping.';
END
GO

-- ============================================================
-- (Optional) Seed test data — xóa hoặc comment khi deploy prod
-- ============================================================
-- INSERT INTO WarrantyCertificates
--     (WarrantyCode, OrderId, OrderItemId, ProductId, UserId,
--      SerialNumber, ProductName, PurchaseDate, WarrantyMonths,
--      StartDate, EndDate, Status)
-- VALUES
--     ('WR-2025-000001', 1, 1, 1, 1,
--      'C02XG0JHJGH5', 'Apple MacBook Pro 14" M3 Pro', '2025-05-01',
--      24, '2025-05-01', '2027-05-01', 'Active');
